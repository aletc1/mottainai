# 0009 · One run per connection: concurrency control for sync

**Status:** accepted (S7). Closes the known gaps listed in [0007](0007-import-execution-model.md).

## Context

Three things can import the same connection: the scheduler (S7), a person pressing "Sync now", and the first import queued by the bank callback (which is also used to reconnect). With two
replicas (`maxReplicas = 2`) the scheduler of each replica also fires. 0007 serialises only "Sync now", and not atomically; the callback checks nothing. Two concurrent runs of one
connection waste the bank's limited accesses and can fight over the same rows.

## Options

- **A PostgreSQL advisory lock.** Rejected: it needs raw SQL, which `TenantFilterBypassTests` bans (invariant 6), and a session-level lock held for an hour does not fit pooled connections or
  a worker that can be resumed by another replica after a crash.
- **A lease row** (what `sync_runs` already is). Chosen.

## Decision

The `sync_runs` row **is** the lock. Its lease and its claim (an update guarded by `xmin`, 0007) stay. Two filtered unique indexes enforce the rest:

- `ux_sync_runs_running (bank_connection_id) WHERE status = 'Running'`: at most one **executing** run per connection, whatever started it. Claiming a run (`Queued` → `Running`) fails with a unique
  violation while another run of the connection is `Running`; the worker skips it, it stays `Queued`, and the next poll takes it once the other ends. A run whose lease expired goes
  `Running` → `Running` (the same row), so it never conflicts with itself. The violation is recognised in Infrastructure (`ImportQueueProcessor`); `Application` never sees an Npgsql type.
- `ux_sync_runs_window (bank_connection_id, scheduled_for) WHERE scheduled_for IS NOT NULL`: two replicas that fire the same window enqueue one run per connection. The window itself is a row of
  `sync_windows` with a unique `window_at`, so only one replica plans it.

What each trigger does when a run of the connection is already queued or running:

| Trigger | Behaviour |
|---|---|
| Callback (first import, reconnect) | Always enqueued, never dropped; it waits for the running run |
| Manual | Refused with `import-in-progress` (as in S6). The check and the insert are not atomic, but the worst outcome is two **serial**, idempotent runs |
| Scheduled, retry | Skipped, reason `in-progress` |

**Time budget.** An incremental run has `Sync:RunTimeBudget` (default 20 minutes). A run that exceeds it ends `Failed` with `time-budget` and is **not** requeued (the connection backs off, see [sync.md](../sync.md)). An initial import has no budget (about an hour, 0007). A shutdown still gives the run back to the queue.

**Migration.** It first fails any duplicate `Running` rows, then creates the indexes. The previous revision, still serving during a rollout, can at worst fail one account of a run (`Partial`);
importing is idempotent.

## Consequences

- No new Azure resource or role, and the same path locally, in tests and in Azure.
- The scheduler's own work (listing tenants, enqueuing) is not exclusive; correctness rests on the two indexes, so a second replica does no harm.
- A manual press racing the scheduler can still make two runs in a row; that costs a repeated, idempotent import, not duplicates.
