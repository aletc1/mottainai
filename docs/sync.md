# Synchronisation (S7)

How Mottainai keeps every bank connection of every family up to date without anyone pressing a button. The decisions behind it are in
[0007](decisions/0007-import-execution-model.md) (the queue), [0008](decisions/0008-pending-booked-reconciliation.md) (pending to booked),
[0009](decisions/0009-sync-concurrency-control.md) (one run at a time) and [0010](decisions/0010-pending-in-totals.md) (pending in the totals).
The import engine itself (S6) is described in [enable-banking-client.md](enable-banking-client.md).

## 1. The schedule

- Two windows a day, **06:30 and 18:30 Europe/Madrid**, evaluated on the wall clock: they follow daylight-saving time (05:30 and 04:30 UTC at 06:30 local in winter and in summer).
- The scheduler is a hosted service inside `ca-web` (`SyncScheduler`), next to the import worker. It does not import anything itself: it **enqueues** one `Scheduled` row in `sync_runs`
  per usable connection, and the worker runs it, exactly as it runs "Sync now". There is no `caj-sync` job and no Quartz.
- Each tick (`Import:PollInterval`) the pure `SyncWindowPlanner` answers "which window is due?". A window missed by a restart or a deployment is still planned if it is
  less than `Sync:CatchUp` (6 h) late.
- **Two replicas plan a window once**: `sync_windows.window_at` is unique, so the loser of the insert stops, and `ux_sync_runs_window (bank_connection_id, scheduled_for)` is the second net.
- **A window planned by a process that stops** (a deployment over 06:30) is not lost: `sync_windows.planned_at` is set only when every connection has been looked at. A window with no `planned_at` is not closed, and once it is 5 minutes old the next tick takes it over and queues the connections that have no run yet (the unique index keeps a still-living first planner safe). One whose planner never came back is closed after `Sync:CatchUp`.
- **Units of work**: the tenants with connections are listed in the explicit, logged system scope; then each tenant is processed in its own tenant scope with its own `DbContext`, and each
  run is its own unit. One failing connection never stops the others.
- Time zone: `Europe/Madrid` from the system database. **The production image (`aspnet:10.0-noble-chiseled`) has no tzdata** (checked 2026-12-12: no `/usr/share/zoneinfo`), so in Azure `SyncTimeZone` uses the built-in EU rule (daylight saving from the last Sunday of March to the last Sunday of October, both at 01:00 UTC), which gives the same instants as the real zone; a unit test compares the two for every hour of a year. Another `Sync:TimeZone` value needs tzdata in the image.
- When a window's runs have all ended, the window is closed: `sync_windows` gets its counts (connections, succeeded, failed, skipped by reason, new/updated/reconciled/cancelled/missing,
  budget used) and `finished_at`. **Counts only, never movement data.**

### Configuration (`Sync:*`)

| Key | Default | Meaning |
|---|---|---|
| `Enabled` | `true` | Turns the scheduler off (tests, local work). The import worker is unaffected |
| `TimeZone` | `Europe/Madrid` | Zone of the windows |
| `Windows` | `06:30`, `18:30` | Local times (HH:mm); empty means the defaults |
| `CatchUp` | `06:00:00` | How late a window may still be planned |
| `UnattendedDailyLimit` | `4` | Bank accesses without a person present, per connection, in any rolling 24 h |
| `OverlapDays` | `7` | An incremental fetch starts this many days before the last booked movement |
| `PendingCancelAfterDays` | `10` | Days a pending movement the bank stopped returning waits before it is cancelled |
| `RunTimeBudget` | `00:20:00` | Longest an incremental run may take (an initial import has none) |
| `BackoffBase` / `BackoffCap` | `00:30:00` / `12:00:00` | First wait after a transient failure, and the ceiling |

`FailuresForAttention` (3 consecutive failures) and `ExpiringSoonDays` (3) are domain constants, not options.

## 2. Bank limits: the budget and the backoff

A bank may refuse more than a few accesses a day when **no person is present** (PSD2: four per day by default). Mottainai therefore counts them per connection.

- **One unattended run is one access.** (Every run still calls `details` for each account; skipping it for known accounts was considered and not built.) A run is marked `unattended` when it is claimed with no PSU context: scheduled and retry runs, a run resumed by another replica, a family Owner syncing somebody
  else's connection, or a run whose PSU headers the bank rejected. The mark is saved **before the first bank call**, so a crash cannot make the count run short.
- **"Sync now" by the connection's owner sends the PSU headers and does not count.**
- Before enqueueing, the scheduler counts the connection's unattended runs (and waiting scheduled or retry runs) in the last 24 h; at `UnattendedDailyLimit` the connection is skipped with the
  reason `budget`. Two scheduled windows plus two retries fit in the default four.
- The spike measured no limit in the sandbox; the real limit of each bank is to be checked on the production run and the option adjusted.
- **Backoff** after a transient failure (`rate-limited`, `bank-unavailable`, `time-budget`): `next_attempt_at = now + max(Retry-After, min(30 min × 2^(n−1), 12 h))`, where n is the number of
  failures in a row. Until then the scheduler skips the connection (`backoff`); once it is due, the **retry sweep** of the same tick queues one `Retry` run if the budget allows.
  A success resets the counter. A *partial* run (some accounts imported, one keeps failing for its own non-transient reason, such as a closed account) is not a failure of the connection: it resets the counter, and the run lists that account's code. A manual "Sync now" is the person's own call and is not held back.
- A session that expired or was revoked is not retried: the status changes and a person must reconnect. A reconnect resets failures and the wait.
- **Total failures with a non-transient code** (for example `consent-invalid`-type codes or `unexpected`) are counted as failures in a row but set no wait: the connection stays usable and the **next scheduled window tries again**, which spends one of the day's accesses. After three in a row the status shows Error and the banner asks for attention; a reconnect clears it. Nothing is stored as Error by a sync.

## 3. What one run does

1. **Claim** (`Queued` → `Running`): the unique index `ux_sync_runs_running` allows one running run per connection. If another run of the connection is running, the claim loses and the row stays `Queued`
   until the other ends. A *scheduled* or *retry* run is skipped when one is already active; a *manual* one is refused (`import-in-progress`); a *callback* (first import or reconnect) always waits its turn.
2. **Incremental fetch**: balances every run (a snapshot is stored only when a value changed), booked movements from `last booked date − OverlapDays`, and the pending movements from the
   oldest open pending one (at most 90 days back).
3. **Upsert** with the S6 deduplication ([0001](decisions/0001-transaction-deduplication.md)): nothing the bank already told us is inserted twice.
4. **Reconcile** pending to booked (section 4), cancel stale pending, flag vanished booked movements.
5. **Post-sync hook** (`IPostSyncPipeline`): two steps. `MovementTypeStep` sets Income or Expense by sign on rows nobody classified by hand, and heals `Unknown` ones. `ClassificationStep` (S8)
   runs the rules engine on the new rows nobody classified yet (no source, or only the MCC map) and records **one `PostSync` change set per run and account** ([classification.md](classification.md)). It also pairs a new
   movement with the opposite leg of a transfer between the family's own accounts that another account's earlier sync imported (same amount, at most 3 days apart, a single closest candidate; classification.md section 3).
   Both are idempotent and never touch a manual value or a locked row. A hook failure is the soft code `post-sync-failed` and never fails the import.
6. **Finish**: duration, counters, failure count and next attempt are stored on the run and the connection; metrics and, when needed, alert log events are emitted.
7. A run that exceeds `RunTimeBudget` becomes `Failed time-budget` and is **not requeued** (a shutdown still requeues).

**Two consecutive runs with the same bank answer change nothing**: every counter is 0, no balance row, no audit row, no `updated_at`.

## 4. Pending to booked

Full rules in [0008](decisions/0008-pending-booked-reconciliation.md). In short:

- A pending movement is **kept** with its own row. When it books, the pending row becomes `Superseded` and points to the booked one (`superseded_by_id`); both stay for audit.
- Match order per account: same `entry_reference` (updated in place, rule `reference`); otherwise tiers T1 (same amount, ≤ 3 days, similar text), T2 (same amount, −1..+10 days), T3 (amount within the
  larger of 20 % and 2.00, with similar text). Same account, currency and sign are always required. Pairs are assigned one-to-one, deterministically: tier, then smallest amount gap, then date gap,
  then similarity, then the older pending row.
- A manual classification on the pending row is copied to the booked row when that has none.
- A pending movement the bank stopped returning and that did not book is first flagged (`missing_from_source_at`) and, after `PendingCancelAfterDays`, becomes `Cancelled`. Hotel and fuel holds that book
  for a very different amount end up here, which is harmless because pending rows never count in totals.
- A **booked** movement the bank stops returning inside the overlap window is **flagged, never deleted** (`missing_from_source_at`), and the flag clears if it returns. It still counts in totals; the
  app shows a "Review" badge and a `Needs review` filter.
- The audit entry `transaction.reconciled` holds ids and the rule only.

## 5. Pending in totals

Totals, monthly summaries and closed months count **Booked** rows only. Pending rows are listed with a badge and shown as a separate subtotal; `Superseded` and `Cancelled` rows are hidden by default and
never counted ([0010](decisions/0010-pending-in-totals.md)).

## 6. Connection statuses

Computed from the stored status, `valid_until`, the failure count and `next_attempt_at` (`BankConnection.StatusAt`), in this priority:

| Status | When | What the person sees |
|---|---|---|
| Revoked | the connection was revoked | red badge; reconnect |
| Expired | the stored status is Expired or `valid_until` has passed | red badge and an urgent banner |
| Error | stored Error, or ≥ 3 consecutive failures | red badge and a warning banner with the code |
| Rate-limited | a transient failure and `next_attempt_at` in the future | "Rate-limited, retry hh:mm" |
| Expiring soon | ≤ 3 days to `valid_until` | red badge and an urgent banner |
| Expiring | ≤ 14 days | outline badge and a warning banner |
| Active | otherwise | |

Rate-limited, Expiring and Expiring soon connections are still **usable** (they sync, and "Sync now" works). `GET /api/attention` lists what needs a person (`reconnect`, `expiring`, `failing`, `review`)
and feeds the banner in the app shell; items carry ids, days and technical codes, never bank text. The connection page shows the last successful sync (`last_sync_at`), the last error **code** and the
runs with their counters (new, updated, skipped, reconciled, cancelled, missing).

### Troubleshooting by error code

| Code | Meaning | What to do |
|---|---|---|
| `session-expired` | The bank's consent ended | Reconnect (the status shows Expired) |
| `session-revoked` | The person revoked it at the bank | Reconnect |
| `rate-limited` | The bank answered 429 or `ASPSP_RATE_LIMIT_EXCEEDED` | Nothing: the backoff retries. If it repeats every window, lower `Sync:UnattendedDailyLimit` or read the bank's limit |
| `bank-unavailable` | 5xx or a timeout at the bank | Nothing: the backoff retries |
| `time-budget` | The run exceeded `Sync:RunTimeBudget` | Check the bank's speed; the next window tries again |
| `psu-headers-rejected` | The bank wanted PSU headers on an unattended call | The run continues without them and counts against the budget |
| `period-rejected` | The bank rejected the date window | The first import tries shorter windows; an incremental run does not, and fails with this code (a failure in a row, no backoff). Rare: the window is only 7 days plus the gap since the last run |
| `duplicate-account` | Two accounts share an IBAN hash | See the S6 notes in the connectors guide |
| `post-sync-failed` | The hook failed | The import itself succeeded; look at the logs by run id |
| anything else | Kebab-case of the bank's own error code | [enable-banking-client.md](enable-banking-client.md) error table |

## 7. Running a window by hand

- **In Azure**: press "Sync now" on a connection (owner or family Owner), or wait for the next window. There is no way to fire a whole window early on purpose.
- **Locally**: set `Sync:Windows` to a minute from now (for example `Sync__Windows__0=14:07` with `Sync__TimeZone=UTC`), start the AppHost and watch the run enqueue, run and the
  window close in the Aspire dashboard. Run it again a minute later and confirm every counter is 0. The e2e stack can do the same against the fake bank: `Sync__Enabled=true Sync__TimeZone=UTC Sync__Windows__0=HH:mm npx playwright test` (with a spec that waits).
- The e2e and integration tests turn the scheduler off (`Sync:Enabled=false`) and drive `SyncWindowService.Tick` themselves.

## 8. Metrics and logs

Meter `Mottainai.Sync` (registered in ServiceDefaults): `sync.runs{trigger,status}`, `sync.run.duration`, `sync.connections{outcome,reason}`,
`sync.transactions{kind}` (new, updated, reconciled, cancelled, missing), `sync.budget.used`, `sync.windows{status}`.

Alert-ready log events (stable ids; ids and codes only, `BankingLogGuardTests` proves no financial data):

| Id | Name | Meaning |
|---|---|---|
| 7001 | `SyncWindowFailed` | A window ended with failures and no success |
| 7002 | `ConnectionNeedsAttention` | A connection reached the consecutive-failure threshold |
| 7003 | `ConnectionExpiring` | ≤ 14 days, again at ≤ 3 (once per window) |
| 7004 | `ConnectionExpired` | The connection has to be reconnected |

S11 builds the alerts on these.

## 9. Evidence for "done when" (no personal data)

Run against the production database as an administrator, through the VNet like every database task (docs/infra.md section 5). They return counts, ids and codes only.

```sql
-- Two scheduled windows ran, with their outcome.
SELECT window_at, finished_at, connections, succeeded, failed,
       skipped_not_usable, skipped_backoff, skipped_budget, skipped_in_progress,
       tx_new, tx_updated, tx_reconciled, tx_cancelled, tx_missing, budget_used
FROM sync_windows ORDER BY window_at DESC LIMIT 4;

-- Runs of one window, and a second consecutive run that changed nothing.
SELECT bank_connection_id, trigger, status, scheduled_for, duration_ms, unattended,
       tx_new, tx_updated, tx_reconciled, tx_cancelled, tx_missing, error_code
FROM sync_runs WHERE trigger IN ('Scheduled','Retry') ORDER BY started_at DESC LIMIT 20;

-- A real pending-to-booked reconciliation (ids and the rule, from the audit log).
SELECT at, target_id, details->>'rule' AS rule, details->>'dayDelta' AS day_delta
FROM audit_log WHERE action = 'transaction.reconciled' ORDER BY at DESC LIMIT 10;
```

The same facts are visible in the UI: the connection page lists each run with its reconciled count.
