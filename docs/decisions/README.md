# Decisions

Short records of decisions that are hard to see from the code. One file each: context, decision, consequences.

| # | Decision |
|---|---|
| [0001](0001-transaction-deduplication.md) | How a transaction is recognised again, including two identical ones on the same day |
| [0002](0002-tenancy-model.md) | How tenants are isolated, and what the isolation does not cover |
| [0003](0003-iban-hashing.md) | Masked IBAN plus keyed hash; the full IBAN is never stored |
| [0004](0004-migrations-and-database-roles.md) | Who applies migrations in Azure, as which database role, and what the application may do |
| [0005](0005-external-identity-providers.md) | Sign-in only through Google and Microsoft (OIDC, BFF): sessions, CSRF, issuer validation, invitations, platform admin |
| [0006](0006-jwt-signing-in-key-vault.md) | Enable Banking JWTs signed inside Key Vault with non-exportable keys: certificate per connector, no auto-renew, Certificates Officer |
| [0007](0007-import-execution-model.md) | The bank import runs inside `ca-web` from a queue in the database (leases, no `caj-sync`), and what is left for S7 |
| [0008](0008-pending-booked-reconciliation.md) | Pending movements are kept and reconciled to booked ones by explicit rules; a vanished booked movement is flagged, never deleted (amends 0001) |
| [0009](0009-sync-concurrency-control.md) | One run per connection through filtered unique indexes on `sync_runs`; why not an advisory lock; what each trigger does when a run is active |
| [0010](0010-pending-in-totals.md) | Totals count booked movements only; how pending, superseded, cancelled and flagged rows are shown |
| [0011](0011-ltree-hierarchies.md) | Category and tag hierarchies stored as an `ltree` path of ids; subtrees resolved in memory; the extension created by `caj-dbinit` |
| [0012](0012-classification-precedence.md) | Manual (locked) beats rules (by priority), then the MCC map, then System; tags are a union; what a sync may revisit |
| [0013](0013-change-sets.md) | Draft, apply and undo of bulk changes: snapshots, idempotency, conflicts, expiry and the size limit |
| [0014](0014-mcp-audience-isolation.md) | `/mcp` takes only an audience-bound bearer token and `/api` only the cookie; uncached revocation; Key Vault certificates for the tokens (the exportable-key exception) |
| [0015](0015-mcp-tenant-binding-at-consent.md) | The family is bound once, at consent, from the session; single-use consent ticket; membership re-proven on every call and refresh |
| [0016](0016-mcp-two-step-writes.md) | MCP writes are propose, show, apply, undo; the size ceiling at every step; what is not exposed and why |
| [0017](0017-market-data-global-reference.md) | Market data is global reference data (an exception to invariant 6, like `mcc_map` but written by the app's own jobs): no family data in it, ordinary data rights, refresh runs as their own lock |
| [0018](0018-mcp-direct-save-of-analyses.md) | A saved investment analysis is a direct, additive, deletable save (an exception to 0016's drafts), and why classification writes still need drafts |
| [0019](0019-imported-card-statements.md) | Credit card statements imported from files: the bank charge leaves the totals through a link, from a date |
