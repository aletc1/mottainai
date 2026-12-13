# 0002 · Tenancy model

**Status:** accepted (S3)

## Context

One tenant is one family, and a family's data must never be visible to or writable by another. A single missing `WHERE` clause is enough to
leak financial data, so isolation cannot depend on every query being written correctly.

## Decision: defence in depth

1. **`tenant_id` on every business table** (`NOT NULL`): `tenant_members`, `eb_applications`, `bank_connections`, `bank_accounts`,
   `bank_account_holders`, `balances`, `transactions`, `categories`, `classification_rules`, `sync_runs`, `audit_log`. `tenants` is the tenant itself.
   A test fails for any entity that is neither tenant-scoped nor on the explicit allowlist (`mcc_map`, the INV-1 market tables of [0017](0017-market-data-global-reference.md), ASP.NET Identity tables).
2. **Global query filters** generated for every `ITenantScoped` entity. They read members of the **DbContext instance**, never a captured service:
   EF caches the model once per context type, and a captured tenant would leak the first tenant to everyone.
3. **No scope means an exception, not an empty result.** The filter is `IsSystem || TenantId == FilterTenantId`, and `FilterTenantId` throws
   `TenantContextMissingException` when there is neither a tenant scope nor a system scope. An empty result would hide the bug.
4. **System scope** (`ITenantScopeFactory.BeginSystemScope(reason)`) is the only way to see more than one tenant. It is explicit, logged with a
   fixed technical reason, and used for tenant provisioning and for the sync job listing tenants (which then opens a tenant scope per unit of work).
   Writes in it must name their tenant.
5. **SaveChanges guard**: inserting, updating (original and current `tenant_id`) or deleting an entity of another tenant throws
   `TenantViolationException`. An unset `tenant_id` is stamped in a tenant scope.
6. **Composite foreign keys** `(tenant_id, x_id) → parent(tenant_id, id)` on every reference between tenant tables, so PostgreSQL itself rejects a
   cross-tenant reference. `holder`/`owner` user columns point at `tenant_members(tenant_id, user_id)`, because `AspNetUsers` has no `tenant_id`.
   Optional composite keys (category, transfer pair) have no navigation properties, so EF never tries to null `tenant_id` when it clears the optional half.
7. **Row-Level Security (M2) needs no schema change**: `tenant_id` is already everywhere, and the application role does not own the tables
   ([0004](0004-migrations-and-database-roles.md)), which is what makes RLS bind it (a table owner is exempt). Later: a per-connection `SET app.tenant_id`
   from an interceptor and policies on `current_setting`.

## What it does not cover

`IgnoreQueryFilters()`, `ExecuteUpdate`/`ExecuteDelete` (filters apply, the guard does not), `ExecuteSql*`/`SqlQuery` and raw SQL through `NpgsqlDataSource` (neither applies)
step around the guard. A unit test rejects them in the product code, with a short allowlist reviewed in the PR (the migrate step runs as the owner
and applies migrations and the global MCC seed only). The ASP.NET Identity tables are global on purpose: a user is looked up before any tenant is known.

**One DbContext per unit of work, never reused across a scope change.** The change tracker is not scoped: `Find`/`FindAsync` returns an entity that is
already tracked without applying the filter, so a context that loaded tenant B's row under the system scope would hand it back later under tenant A (a test,
`Find_ReturnsAnAlreadyTrackedEntity_...`, documents it). The sync job therefore opens a new context (from the DI scope) for each tenant it works on.

## People inside a tenant

Every member sees all of the tenant's data. Accounts belong to people through `bank_account_holders (tenant_id, bank_account_id, user_id, share)`,
and the shares of an account sum to 1. The family view is `SUM(amount)`; the person view is `SUM(amount * share)`, so per-person totals add up to
the family total and a joint account's expense is split, never counted for each holder. Transfers between family accounts are `InternalTransfer`
and are neither income nor expense in either view.
