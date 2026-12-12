# 0007 · The import runs inside `ca-web`, from a queue in the database

**Status:** accepted (S6)

## Context

Connecting a bank has to import the whole history the bank gives, and it can take close to an hour for a slow bank. It starts when the person comes back from the bank,
it has to survive a restart or a deployment (the revision swap is the real risk, since `ca-web` never scales to zero), and it must not need a second kind of
process: the architecture says background work runs inside `ca-web` (S7 adds a scheduler), `minReplicas = 1`, `maxReplicas = 2`, and there is no `caj-sync`.

The alternative was an Azure Container Apps Job execution started by the callback. It isolates the import completely, but it needs a new job, a `sync <id>` verb, an identity with
Key Vault `Crypto User` and database access, and the permission to start the job (a new role, with its PR reason, `bootstrap.sh` and roles table). It also cannot carry the PSU headers
(who is at the bank's door) without persisting them. It would still need a second, local execution path for development and the tests.

## Decision

**The table `sync_runs` is the queue, and a `BackgroundService` in `ca-web` (`ImportWorker`) is the consumer.** S7 puts a scheduler (no Quartz: two fixed times do not need it) on top of the same executor.

- A run is inserted `Queued` (by the callback, by "Sync now") and the in-process `ImportSignal` wakes the worker at once. The worker also polls every 60 s (`Import:PollInterval`)
  for runs that are `Queued`, or `Running` with an expired lease. Whoever finds one is its worker.
- **Claiming** is an EF update guarded by `xmin`: of two replicas only one wins; the loser skips the run. No raw SQL, no `SKIP LOCKED` (invariant 6).
- **Lease.** A claimed run has `lease_until` (90 s, `Import:Lease`), renewed every 30 s from a separate context. A run whose worker died is resumed after its lease expires. A run taken
  five times (`Import:MaxAttempts`) without finishing is `Failed` with `error_code`, not resumed again. On a graceful shutdown the run is put back to `Queued`.
- **Resuming is re-running**: the import is idempotent (ADR 0001), and an account already `Succeeded` in this run is skipped. One account failing does not stop the others; the run ends `Partial`.
- **Scopes.** The worker lists the tenants with work in the **system scope** (one of the documented uses: the sync job's tenant listing) and runs each run in a **tenant scope** with its own `DbContext`
  per account (never reusing one across a scope change, ADR 0002).
- **PSU headers** (IP, user agent, language) are held **in memory** by the `ImportSignal` for the first attempt and **never persisted**. They are sent only when the person who asked is the
  connection's owner (the person at the bank's door); a family Owner syncing someone else's connection sends none. A run resumed after a restart, or claimed by the other replica, runs without them;
  a bank that rejects them (`PSU_HEADERS_REJECTED`) is retried without them for the rest of the run.
- **History depth.** The first import asks `strategy=longest` where the adapter says it is reliable, otherwise it walks a ladder (10 y, 5 y, 2 y, 1 y, 90 d) on `TransactionsPeriodRejected`
  and records the depth reached per account (`sync_run_accounts.strategy`). "Sync now" is incremental: from the last booked date minus 7 days.
- **Joint accounts** are one `bank_accounts` row with a row per connection in `bank_connection_accounts`; the connection that first imported it is the source. The same account reached by a second
  connection (same identification hash or same IBAN hash) is linked, not imported twice.

## Consequences

- No new Azure resource, role or secret. Start-up latency is nil, and the same path runs locally, in the tests and in Azure.
- **Known gaps, left for S7** (closed by [0009](0009-sync-concurrency-control.md) and [0008](0008-pending-booked-reconciliation.md)) (none loses data, because the import is idempotent):
  - The run is inserted `Queued` and woken in-process; it is not claimed at insert time. If the *other* replica happens to claim it from the poll first, it runs without the PSU headers.
  - "Sync now" refuses a second press while a run is `Queued` or `Running`, but the check and the insert are not atomic, and the callback (also used to reconnect) does not check at all. Two runs of
    the same connection can therefore exist at once, and two replicas can import the same accounts concurrently; the unique indexes make the loser fail its account (`Partial`) rather than duplicate.
    S7 should serialise per connection (a partial unique index on active runs).
  - A booked movement is never downgraded or deleted by a later run, and the pending set is replaced inside the fetched window only. Reconciliation of a pending movement that never became booked is S7's.
  - A repeated `entry_reference` inside one response falls back to the hash-and-occurrence path; the Mock ASPSP's "longest" is not trusted (`LongestStrategyIsReliable = false`).
- A deployment kills the process: the run resumes on the new revision after the lease expires (up to 90 s) or at once on a graceful shutdown.
- The import competes with web requests for CPU and memory in the same container; the first import is the only heavy one, and S11 revisits the sizing if it matters.
