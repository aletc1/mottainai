# 0004 · Migrations and database roles

**Status:** accepted (S3). The pipeline path is verified by tests and Bicep/shell checks; its first run in Azure is pending (see the checklist in [infra.md](../infra.md#5-database-roles-and-migrations)).

## Context

The database is private: neither a laptop nor a GitHub runner can reach it. The application connects with a Microsoft Entra token as its password,
which only the application's data source knows how to obtain. And the application must not be able to change the schema or its own audit trail.

## Decision

**Who runs migrations.** The application image itself, as `dotnet Mottainai.Web.dll migrate`, in a Container Apps Job `caj-migrate` inside the VNet.
Not an EF bundle (it has no Entra-token-as-password logic) and not a runner step (it cannot reach the database). The runtime image is chiselled (no
shell), so the job uses the exec form. `migrate` builds a minimal host (no web server, no IBAN key), applies the migrations, narrows the
application role's rights ([AppRoleGrants]) and applies the MCC seed, all idempotent. Locally the AppHost runs the same verb as a one-shot resource that
`web` waits for. **Migrations and seeds never run at application start-up**: a database-down start must stay unready rather than crash, and the
application role has no DDL anyway.

**Pipeline order** (`deploy.yml`, when a release is cut): `azd provision` (runs `caj-dbinit`) → `azd publish` the image → `caj-migrate` with that image → `azd deploy
--from-package` the same image → smoke test. The image is migrated and deployed as one artifact.

**Roles.** Two NOLOGIN group roles created by `infra/dbinit/roles.sql` (the same file the integration tests run):

| Role | Members | Rights |
|---|---|---|
| `mottainai_owner` | the `dbadmin` identity (the login of `caj-dbinit` and `caj-migrate`) | owns every table and the migration history; the only one with `CREATE` on `public`. The migrate step switches to it with `SET ROLE` on each connection |
| `mottainai_app` | the application's managed identity | `SELECT/INSERT/UPDATE/DELETE` on the owner's tables by default privileges; **no** access to `__EFMigrationsHistory`, `SELECT` only on `mcc_map`, `INSERT`/`SELECT` only on `audit_log`; no DDL; cannot become the owner. The INV-1 market tables (global reference data the app's own jobs write, [0017](0017-market-data-global-reference.md)) keep the default data rights and are not narrowed |

Separating owner from application is also what makes M2's Row-Level Security effective: a table owner is exempt from it.

**Identity of the job.** `caj-migrate` carries two identities: `dbadmin` for PostgreSQL (`AZURE_CLIENT_ID` selects it) and the application identity for pulling the image
(it already has `AcrPull`). No new Azure role, so the conditioned role administrator in `bootstrap.sh` is unchanged.

## Consequences

- Migrations run **before** the new revision, with the previous one still serving: each migration must work for both (expand, then contract).
- A plain `azd up` from a laptop skips migrations (it has no step between publish and deploy): run
  `sh infra/hooks/run-job.sh caj-migrate <image>` after `azd publish`.
- Unverified until the first run in Azure: that the Entra administrator may `CREATE ROLE`, `GRANT` and `ALTER DEFAULT PRIVILEGES` as written, and that
  `azd deploy --from-package` accepts a registry reference on the version CI installs. `docs/infra.md` lists what to check and the fallback.

[AppRoleGrants]: ../../src/Mottainai.Web/Infrastructure/Persistence/AppRoleGrants.cs
