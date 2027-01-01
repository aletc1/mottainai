# CLAUDE.md

Guidance for Claude Code (and humans) working in this repository.

## Project overview

Mottainai is a multi-tenant family finance aggregator: a PWA (React) served by an ASP.NET Core 10 API, PostgreSQL for
data, Enable Banking (PSD2 AIS) for bank data, Azure for hosting. One tenant is one family; every member sees all of the
tenant's data. See [README.md](README.md) and [docs/architecture.md](docs/architecture.md).

**Session plan**: [docs/milestone-1-sessions.md](docs/milestone-1-sessions.md). Work is done one session at a time
(S1, S1b, S2…S11). **S1 (scaffolding) is done; S1b (Enable Banking spike) is done for the sandbox, and its real-bank run is deferred until after S3 and S4; S2 (Azure infrastructure and CI/CD) is live on its public hostname through the shared Front Door and its pipeline has deployed `main` successfully (2026-12-11); S3 (data model and multi-tenancy) is implemented and tested locally, and its first run in Azure, which is also the first run of `caj-migrate`, is pending; S4 (authentication with Google and Microsoft, family tenant, invitations) is implemented and tested locally, and needs the provider registrations and Key Vault secrets of docs/infra.md section 12 before it can run in Azure; S5 (Enable Banking client) is implemented and tested locally and its proof in Azure is pending; S6 (connectors, bank connection, first import, minimal views) is implemented and tested locally, and is ✅ only once a person has connected a real bank in production and the checklist of docs/guia-conectores.md passes; S7 (scheduled, robust sync, run inside `ca-web`) is implemented and tested locally, and is ✅ only once production has run two scheduled windows and reconciled a real pending movement (docs/sync.md section 9), S8 (hierarchical classification, rules, change sets) is implemented and tested locally and is ✅ only once the Housekeeping scenario has run on the real history in production, S9 (MCP server for Claude with its own OAuth server) is implemented and tested locally and is ✅ only once Claude has been connected in production and the Housekeeping conversation has run (its certificates must exist first: docs/infra.md section 13), S10 (dashboard and PWA) is implemented and tested locally and is ✅ only once both of you have installed it on a phone in production and read the Housekeeping evolution there, INV-1 (the investment path's market explorer and asset page, parallel to M1) is implemented and tested locally and is ✅ only once the catalogue is loaded in production and two scheduled end-of-day windows have run on their own (docs/market-data.md section 11), INV-2 (market information for Claude over MCP, the `analyze_asset` prompt and the "Claude's analysis" block) is implemented and tested locally and is ✅ only once Claude connected in production with the new scopes has analysed an asset, saved it after the person agreed, and both members see it on the asset page (docs/market-data.md section 12), INV-4 (home market, region, sector and annual accounts for every stock of the catalogue; Yahoo call by call for Germany, Switzerland and the smaller regions, the official bulk sources follow in INV-5) is implemented and tested locally and is ✅ only once the nightly `Fundamentals` run has covered the universe in production and `/admin` shows the coverage per region (docs/market-data.md section 13), INV-5 (official accounts with their publication dates, up to ten fiscal years, the report text for Claude and classification: part A the US from the SEC with SIC, part B Europe from the ESEF register on filings.xbrl.org with Wikidata) is implemented and tested locally and is ✅ only once the first bulk SEC pass and the first nights of the ESEF run have completed in production and `/admin` shows the SEC coverage and the per-country ESEF coverage (docs/market-data.md sections 14 and 15), INV-6 (the weekly funnel: global rank, valuation range and focus movements for US and Europe) is implemented and tested locally and is ✅ only once the first two weekly runs have completed on their own in production, `/admin` shows the counts per stage and region, the second run has movements with reasons and `get_focus_list("global")` answers from Claude (docs/funnel.md section 12), INV-7 (the warning checks, "Comprobaciones": plain-language lights per stock under five questions) is implemented and tested locally and is ✅ only once a `Checks` run has completed on its own after a weekly funnel run in production, `/admin` shows the counts per level and region, and Claude's `explain_checks` has explained a stock with alerts without advice (docs/checks.md section 14), INV-7b (the long-term checklist: growth, ROIC, ROE, net margin, P/E band, PEG, price over free cash flow and interest coverage as checks, the initial screen of nine criteria with its explorer filter, the thirteen questions on the stock page and analysis schema version 2) is implemented and tested locally and is ✅ only once, in production, the SEC and ESEF accounts have been read again with the two tax figures, a stock's page shows the checklist tab with its nine criteria adding up, and Claude's `analyze_asset` has saved an analysis with the checklist sections that the tab shows (docs/checks.md section 14), INV-8 (the "En el foco" page, the funnel block on the asset page and the explorer's filters) is implemented and tested locally and is ✅ only once, in production, on a phone and on a desktop, both members have read the global and a regional list of the latest Monday run with its movements and reasons, used the filters, and opened an asset page whose funnel block explains why the stock is or is not ranked (docs/funnel.md section 13), and S11 (hardening, observability and go-live) is in progress; as of 2026-12-13 production has sign-in, the family and a real bank import, and M1 is ✅ only after a 7-day burn-in (docs/milestone-1-sessions.md)** (see [docs/infra.md](docs/infra.md)). Do only the session you were asked to do; the later ones (auth, data
model, banking, sync) must not leak into earlier ones.

## Core invariants

These take precedence over everything else in this file.

1. **Don't assume. Don't hide confusion. Surface tradeoffs.** If something is ambiguous or has meaningful
   alternatives, say so before proceeding.
2. **Minimum code that solves the problem. Nothing speculative.** No extra abstractions or future-proofing.
3. **Touch only what you must.** Scope changes tightly; clean up only your own mess.
4. **Define success criteria and verify them.** Build, test or observe the behaviour before reporting done.
5. **Money is `decimal`, never `float`/`double`.** In PostgreSQL: `numeric(18,2)`.
6. **`tenant_id` on every business table** (the global exceptions are `mcc_map` and the INV-1 market tables, which hold no family data: [0017](docs/decisions/0017-market-data-global-reference.md)) and a global EF Core filter. Never query across tenants. Tenant data is reached only through a
   tenant scope (`ITenantScopeFactory.BeginTenantScope`) or the explicit, logged system scope; without either, a query throws. Never use
   `IgnoreQueryFilters`, `ExecuteUpdate`/`ExecuteDelete` or raw SQL on tenant data (a test enforces it). Every reference between tenant tables is a
   composite foreign key with `tenant_id`. [docs/decisions/0002](docs/decisions/0002-tenancy-model.md).
7. **No financial data in logs or telemetry**: no amounts, IBANs, transaction descriptions or counterparty names. Log
   technical IDs only. Health responses report statuses only, never exception text. The bank redirect
   (`/banking/callback`) and the sign-in callbacks (`/auth/callback/*`) carry a one-time authorisation code and the `state` in their query string: request logs are
   off (`Microsoft.AspNetCore: Warning` in `appsettings.json`) and the trace tag `url.query` is redacted for those paths
   (`ServiceDefaults`). Keep both when S6 turns the bank callback into the real flow.
8. **No secrets in the repository.** Enable Banking private keys never touch the repo, the database, logs or the
   frontend (`*.pem`, `*.key` are git-ignored). Dev-only throwaway values are the only exception (the local `Iban:HmacKey`, allowed in `.gitleaks.toml`).
   **A full IBAN is never stored or logged**: masked form plus HMAC hash, and `raw` payloads and free text go through `RawPayloadSanitizer`
   ([0003](docs/decisions/0003-iban-hashing.md)).
9. **The service worker caches only the app shell.** `/api` responses are never cached, and navigations to server routes
   (`/api`, `/banking`, `/health`, `/alive`) bypass the shell fallback. Do not add `runtimeCaching`.
10. **No token ever reaches the browser** ([0005](docs/decisions/0005-external-identity-providers.md)). Sign-in is only Google and Microsoft through the
    BFF: `SaveTokens=false`, one encrypted `__Host-` session cookie that references a server-side session. No local passwords; no account is created, matched
    or linked by e-mail (the only e-mail rule is the fenced platform-admin nomination). `/api` and `/auth` answer 401/403 JSON, never a redirect, and every
    unsafe request passes the three CSRF layers. An architecture test bans e-mail lookups and `SignInManager`/`UserManager`.
11. **Port 7443 is frozen.** `https://localhost:7443/banking/callback` is registered in Enable Banking, which matches it
    exactly.
12. **Azure stays private and secret-free** (see "Azure deployment"). PostgreSQL has no public endpoint and no firewall
    rule, authentication is Microsoft Entra only (no password), and nothing sensitive goes into `infra/`, workflows or
    container environment variables: the repository is public.

## Commands

```bash
# Run everything locally (PostgreSQL container + API + Vite), one command
dotnet run --project src/Mottainai.AppHost        # or: aspire run

dotnet build                                       # warnings are errors
dotnet test                                        # all tests (integration needs Docker)
dotnet test --filter "Category!=Integration"       # everything that needs no Docker container
lefthook install                                   # once per machine: secret and bank-data gates (see README)

dotnet run --project src/Mottainai.Web -- migrate   # apply EF migrations + seeds and exit (AppHost does it; the pipeline runs it as caj-migrate)
dotnet ef migrations add <Name> --project src/Mottainai.Web --output-dir Infrastructure/Persistence/Migrations   # dotnet tool restore first

# Browser tests (S4, S6): Playwright against a mock OIDC provider, a fake Enable Banking and an ephemeral PostgreSQL (needs Docker, openssl and node)
cd e2e && npm ci && npx playwright install chromium && npx playwright test

# Azure (S2): infra/ is Bicep, azd provisions it; details and manual steps in docs/infra.md
infra/bootstrap/bootstrap.sh                       # once: resource group, identities, Entra group, OIDC, GitHub environment
azd env new prod --subscription <id> --location spaincentral   # then azd env set ... (docs/infra.md section 3)
azd up                                             # provision (+ caj-dbinit) and deploy, NO migrations; CI also runs caj-migrate (docs/infra.md section 5)
azd provision / azd deploy                         # each half on its own
az bicep build --file infra/main.bicep && az bicep lint --file infra/main.bicep   # must be clean (CI runs it)
docker build .                                     # the production image (API + built SPA); CI builds it too
azd down --force --purge                           # tear down (Key Vault purge protection caveat: docs/infra.md section 8)

cd web
npm ci
npm run dev                                        # normally started by the AppHost
npm run lint && npm run build                      # must pass
npm run format                                     # Prettier (120 columns, single quotes, no trailing commas)
```

Local ports: Web https://localhost:7443 (http 5080; serves the SPA only from a build in `wwwroot`, so `/` is a 404 under
the AppHost: use Vite for the UI), Vite http://localhost:5273, PostgreSQL localhost:5433, Aspire
dashboard https://localhost:17443. Vite is on 5273 because 5173 is used by the Trustalia project, which is often
running on the same machine.

The local PostgreSQL container (`mottainai-postgres`, volume `mottainai-pgdata`) is persistent and shared by every
worktree, so only one checkout can run the AppHost at a time. Reset: `docker rm -f mottainai-postgres && docker volume rm mottainai-pgdata`.

SDK: `global.json` pins .NET 10 (the machine may also have newer SDKs installed).

## Architecture

One backend project, `src/Mottainai.Web`, organised by folder and namespace (`Mottainai.Web.*`):

```
Domain/           entities, value objects. Depends on nothing.
Application/      use cases: Commands/{Area}/X.cs (request) + X.Handler.cs (handler); abstractions
Infrastructure/   implementations of Application abstractions (EF Core, Enable Banking, Key Vault)
Controllers/      thin HTTP adapters
Views/            pure renderers (e.g. the banking callback page)
Hosting/          pipeline helpers (static files, SPA fallback)
```

Dependency rule (enforced by review):

- `Domain` depends on nothing.
- `Application` uses `Domain` and its own abstractions; never `Infrastructure`, ASP.NET or Npgsql types.
- `Infrastructure` implements what `Application` declares.
- `Controllers` contain no business logic: they build a request and call `IMediator.Send`.

Other projects: `Mottainai.AppHost` (local orchestration only; Azure uses `infra/` and the root `Dockerfile`) and
`Mottainai.ServiceDefaults` (OpenTelemetry, health checks, resilience; referenced by Web).

Background work runs as hosted services inside Web (the import worker of S6 and the S7 sync scheduler, which only enqueue and run `sync_runs` rows), not as a separate Job and not with Quartz, so the Azure Container App must
keep `minReplicas >= 1`.

### CQRS with DispatchR

A request and its handler live in two files in `Application/Commands/{Area}/`:

```csharp
// Application/Commands/Health/GetHealthStatus.cs
public sealed record GetHealthStatus : IRequest<GetHealthStatus, ValueTask<HealthStatusDto>>;

// Application/Commands/Health/GetHealthStatus.Handler.cs
public sealed class GetHealthStatusHandler(HealthCheckService healthCheckService)
    : IRequestHandler<GetHealthStatus, ValueTask<HealthStatusDto>>
{
    public async ValueTask<HealthStatusDto> Handle(GetHealthStatus request, CancellationToken cancellationToken) { ... }
}

// Controllers/HealthController.cs
var status = await mediator.Send(new GetHealthStatus(), cancellationToken);
```

Handlers are discovered by scanning the assembly (`AddApplication()`); there is nothing to register by hand.

### Persistence and tenancy (S3)

- One `MottainaiDbContext` (Infrastructure/Persistence) over ASP.NET Identity; handlers use the `IAppDbContext` abstraction (EF Core types, no Npgsql).
  Entities are in `Domain/Entities`, mapped in `Infrastructure/Persistence/Configurations` (one class per entity).
- A new tenant-scoped entity: implement `ITenantScoped`, give it a `tenant_id`, make every reference to another tenant table a composite key
  `(TenantId, X)` to `(TenantId, Id)` (an alternate key on the parent), and add a row for it to `TenantTestData.CreateFamilyAsync`.
- Change the schema with `dotnet ef migrations add`; the migration must work with the previous revision running. Reference data (categories template,
  MCC map) is JSON embedded with `WithCulture="false"`; the `migrate` verb applies the MCC map.
- **One DbContext per tenant unit of work; never reuse one across a scope change**: `Find` returns tracked entities without applying the filter ([0002](docs/decisions/0002-tenancy-model.md)).
- Handlers that act for a tenant run inside `ITenantScopeFactory.BeginTenantScope` (`TenantScopeMiddleware` opens it per request from the session). The
  system scope is for provisioning, the sync job's tenant listing, and the sign-in lookups made before a tenant is known (`IPreTenantLookups`,
  `IPlatformAdminQueries`): those open their own `DbContext` and return plain values.

### Authentication (S4)

- Routes: `/auth/*` (login, `/auth/callback/{google|microsoft}`, providers, logout, logout-all, me, csrf, invitation, link), `/api/{invitations,members,account,admin}`; SPA
  routes `/login`, `/invite` (the token is in the URL fragment), `/members`, `/account`, `/admin`, and the public `/privacy` and `/terms` (English and Spanish, no personal data of the
  operator: the repository is public; change them together with the behaviour they describe).
- Providers are `AddOpenIdConnect` schemes, each registered only when configured (the SPA asks `GET /auth/providers` which buttons to show) (`ExternalSignInEvents` hands the validated identity to `CompleteExternalSignIn`); the identity key is
  `sub` (Google) or `tid:oid` (Microsoft, issuer validated with the token's own `tid`). The session store is `PostgresTicketStore` (`auth_sessions`).
- Authorization: fallback policy = Member; `Owner`, `Authenticated` and `PlatformAdmin` are named policies. A new endpoint is protected by default; anonymous
  ones need `[AllowAnonymous]` on purpose.
- Settings live in Key Vault as `Auth--*` secrets (`infra/keyvault/set-secret.sh`, docs/infra.md section 12), never in `appsettings.json`. Locally the AppHost
  runs a mock OIDC provider (`Auth:AllowInsecureProviders`, accepted only with an `http://localhost` public origin).

### Routing rules

- Server routes (`/api/*`, `/auth/*`, `/banking/*`) are always mapped, so an unknown one is a real 404 and never falls through to
  the SPA. Everything else unmatched is a client route and gets `index.html`.
- `/banking/callback` is the real bank redirect in every environment (S6): it answers a 302 to the SPA, never data. `/dev/*` no longer exists. SPA routes must never start with `/banking`; the bank pages are `/banks`, `/connectors`, `/accounts`, `/transactions`.
- `/api/health` is available in every environment. `/health` and `/alive` are Development-only (ServiceDefaults).

## Azure deployment (S2)

`infra/` (Bicep) and the root `Dockerfile` are the source of truth for Azure; the AppHost is local-only and has no Azure
resources. One environment, `prod`, in one resource group, at resource-group scope (azd). Full design, cost and manual steps:
[docs/infra.md](docs/infra.md).

- **One image** serves the API and the built SPA (root `Dockerfile`). It is the only production build path.
- **Values never go in the repository** (it is public): owner, e-mail, group id, budget and domain come from the azd
  environment (`.azure/`, git-ignored) and from GitHub environment secrets and variables. `infra/main.parameters.json` only
  maps variable names.
- **No secrets, no passwords, no keys** in `infra/`, workflows or container environment variables. The app reaches
  PostgreSQL, Key Vault and the registry with a managed identity (`Aspire.Azure.Npgsql` turns an Entra token into the
  database password when the connection string has none). Application Insights has local authentication disabled.
- **Do not add public access to PostgreSQL** (no firewall rules, no `publicNetworkAccess`), and do not reintroduce a
  password. Anything that must run as a database administrator runs inside the VNet (`caj-dbinit` for the roles, `caj-migrate` for the
  migrations, run by `deploy.yml` with the image about to be deployed), never from a laptop or a runner.
- **The application has data rights only** (`mottainai_app`): no DDL, no `__EFMigrationsHistory`, read-only `mcc_map`, append-only `audit_log`; the market tables get the ordinary data rights (0017).
  Tables belong to `mottainai_owner`, used only by `migrate` (`SET ROLE`). Migrations and seeds never run at web start-up, and each migration must
  work with the previous revision still serving. A plain `azd up` skips migrations. [docs/decisions/0004](docs/decisions/0004-migrations-and-database-roles.md).
- **The IBAN HMAC key is created once by hand** (`infra/keyvault/create-iban-key.sh`) and never rotated casually: the app does not start without it.
- **Least privilege**: each role is assigned on one resource. The only roles the app has are `AcrPull`, Key Vault
  `Crypto User`, `Secrets User` and `Certificates Officer` (S5: the `eb-*` connector certificates), and `Monitoring Metrics Publisher`. A new role needs a reason in the PR and an update to
  `docs/infra.md`, the roles table and the conditioned role in `infra/bootstrap/bootstrap.sh`.
- **Every resource is tagged** (`app`, `env`, `owner`) and named `<abbreviation>-mottainai-<env>` (see `infra/main.bicep`).
- `ca-web` keeps `minReplicas >= 1` (the import worker and the S7 scheduler). Probes: start-up and readiness on `/api/health`, liveness on TCP.
- Production is HTTPS only: the ingress redirects, the app adds HSTS behind it (forwarded headers, no
  `UseHttpsRedirection`). Pull-request workflows never sign in to Azure; only `deploy.yml`, in the `prod` environment on
  `main`, does (OIDC, no client secret). Actions are pinned by commit hash.
- Whoever can push to `main` can get code deployed that runs as the app identity: review `infra/` and `.github/` accordingly.
- **A push to `main` does not deploy; merging the Release Please pull request does** (`deploy.yml`: job `release`, then `tested` → `ci` → `deploy` in the same run, because the `prod` environment only accepts `main` and a tag made with the workflow token starts nothing). Versions and `CHANGELOG.md` come from the Conventional Commits (so the commit type matters: `feat`/`fix` reach the changelog); never edit `version.txt` or `CHANGELOG.md` by hand. `release-please-config.json` and [docs/infra.md](docs/infra.md) ("Releasing").
- The public hostname is served by a **shared** Front Door (`infra/frontdoor/add-site.sh`, run by a person, section 4 of docs/infra.md). Keep its route uncached, never enable its access log, and never add WAF rules that match `/banking/callback` or `/auth/callback/*`: the one-time code and `state` of the redirects are in those URLs' query strings.

## Enable Banking client (S5)

Details in [docs/enable-banking-client.md](docs/enable-banking-client.md) and [docs/decisions/0006](docs/decisions/0006-jwt-signing-in-key-vault.md). The rules that matter when touching it:

- Use `IBankDataProvider` (Application) with a `BankCall(connector, aspsp, psu)`; the PSU context is passed by the caller only when the user is present, never inferred.
- **Private keys never leave Key Vault**: a connector's key is a non-exportable certificate key `eb-<id>`, signed with through `IJwtSigner` (`KeyVaultJwtSigner`; `PemJwtSigner` only for local development). Never store a connector key as a secret, never add a lifetime action to its policy.
- Errors are `BankProviderException`s built from technical fields only; the response `message` and `detail` are never copied. Map new codes in `EnableBankingErrorMapper` and its table in the client doc.
- Retry only GETs; never `POST /auth`, `POST /sessions` or `DELETE`. No circuit breaker (one client serves every bank).
- A `Normalized*` DTO never holds a clear IBAN; its `RawJson` is as received and must go through `RawPayloadSanitizer` before it is stored. Bank-specific behaviour goes in an `IAspspAdapter`, not in the mapper.
- No log line, exception or trace tag may carry financial data or the URL query: `EnableBankingLogGuardTests` must stay green and gets a sentinel for anything new.
- The S5 diagnostic endpoint (`/api/admin/diagnostics/connector-key`) is gone (S11). `KeyVaultSigningLiveTests` proves the Key Vault path against a real vault when its variables are set.

## Enable Banking spike (S1b)

The throwaway spike web code was deleted in S6; the real-bank questions are answered by the S6 import (docs/spike-enable-banking.md section 4). What stays:

- `tools/Mottainai.SpikeTools -- analyse | anonymise | check-fixtures`: `analyse` prints aggregates only; `anonymise` writes commit-safe fixtures to `tests/fixtures/enablebanking/<bank>/`;
  `check-fixtures` runs in the hooks. `.spike-data/` is git-ignored and holds real financial data if it exists: never open, print, paste or commit it.
- The integration-test factory ignores user-secrets, so tests never depend on a machine's Enable Banking apps.

## Connectors, bank connection and import (S6)

Details in [docs/enable-banking-client.md](docs/enable-banking-client.md) ("Connecting a bank"), [docs/decisions/0007](docs/decisions/0007-import-execution-model.md) and the family guide [docs/guia-conectores.md](docs/guia-conectores.md) (Spanish, on purpose).

- **A connection goes only through the connecting person's own connector.** Only a connector's owner sets it up; only its owner or a family Owner deletes it. "Sync now" and revoking are for the connection's owner or a family Owner.
- **PSU headers only when the acting user owns the connection**, never inferred or persisted (they live in memory in `ImportSignal`). The client address is `X-Azure-ClientIP`, trusted only when `Hosting:FrontDoorId` is unset or matches `X-Azure-FDID`.
- **The `state` is single use, 15 minutes, stored as a hash, bound to user, tenant, connector and bank**; the callback needs the same user's session (`SameSite=Lax` is what lets the cookie ride the redirect: do not change it) and answers a 302, with the code and state in a URL fragment when there is no session. `POST /sessions` exactly once.
- **The import runs in `ca-web` from `sync_runs`** (a worker with leases, no `caj-sync`, no new Azure role). Keep it idempotent (ADR 0001 dedup): a resumed or repeated run adds nothing. The gaps ADR 0007 listed are closed by S7 (below).
- **One `bank_accounts` row per real account**; a second connection that reaches it only adds a `bank_connection_accounts` link. A sync never overwrites the family's alias, kind, holders or `is_active`; an inactive account is not imported.
- Amounts in the views carry **each row's own currency**; `/api/transactions` never returns the raw payload.
- Config: `Banking:{CallbackUrl,DefaultConnectorCapacity,AllowSandboxConnectors}`, `Import:{WorkerEnabled,PollInterval,Lease,LeaseRenewal,MaxAttempts}`, `EnableBanking:LocalKeys:Path` (local PEM keys, never with `KeyVault:Uri`), `Hosting:FrontDoorId`.
- Local development without Key Vault keeps connector keys as PEM files in `~/.secrets/mottainai/connectors` (outside the repository).

## Scheduled synchronisation (S7)

Details in [docs/sync.md](docs/sync.md) and ADRs [0008](docs/decisions/0008-pending-booked-reconciliation.md), [0009](docs/decisions/0009-sync-concurrency-control.md), [0010](docs/decisions/0010-pending-in-totals.md).

- **The scheduler only enqueues** (`SyncScheduler` → `SyncWindowService`, windows from `SyncWindowPlanner`); the S6 worker runs. It opens the explicit system scope only to list tenants and to aggregate `sync_windows`; every connection is its own tenant-scoped unit of work. No advisory locks (raw SQL on tenant data is banned): **mutual exclusion is the `sync_runs` row plus the two filtered unique indexes** of ADR 0009.
- **A run without a person present is `Unattended` and counts against `Sync:UnattendedDailyLimit`** (default 4 per rolling 24 h). PSU headers only when the acting user owns the connection, as before; a manual "Sync now" by the owner does not count. Backoff is `next_attempt_at`, never a sleep.
- **Pending rows are never deleted**: they become `Superseded` (→ `superseded_by_id`) or `Cancelled`; a booked row the bank stops returning is flagged `missing_from_source_at`, **never deleted**. Totals count Booked only (ADR 0010). Audit entries for reconciliation carry ids and the rule, no amounts.
- **Statuses are computed** by `BankConnection.StatusAt`; a new usable status must also be added to `IsUsableAt` and to the `usable` list in `web/src/pages/banks/connection-actions.tsx`.
- **Classification hook**: add steps to `IPostSyncPipeline` (`IPostSyncStep`), idempotent, never overwriting `ClassificationSource` values set by a person. S8's `ClassificationStep` is the rules engine there.
- **Observability**: meter `Mottainai.Sync`; alert events 7001–7004 (`SyncAlerts`); ids and technical codes only, covered by `BankingLogGuardTests`.
- Config `Sync:{Enabled,TimeZone,Windows,CatchUp,UnattendedDailyLimit,OverlapDays,PendingCancelAfterDays,RunTimeBudget,BackoffBase,BackoffCap}`. Tests and the e2e stack set `Sync:Enabled=false` and drive `SyncWindowService.Tick` by hand.
- API: `GET /api/attention` (what needs a person: ids, days and codes only); `GET /api/transactions` hides `Superseded` and `Cancelled` unless `status=` asks, and takes `flag=missing`.

## Classification (S8)

Details in [docs/classification.md](docs/classification.md) and ADRs [0011](docs/decisions/0011-ltree-hierarchies.md), [0012](docs/decisions/0012-classification-precedence.md), [0013](docs/decisions/0013-change-sets.md).

- **One category per movement, many tags.** Both are N-level trees with an `ltree` path of ids (never names). Application never sees `LTree` (a converter in Infrastructure); subtrees are resolved in memory with `TreeIndex` and `ids.Contains`. The extension is created by `caj-dbinit`, not by a migration.
- **Precedence**: Manual (`manual_locked`) > Rule (priority ascending) > MCC > System. Rules never change a locked category or type; tags are a union and a person's tags are never removed. A sync only evaluates unclassified rows.
- **Every bulk change is a change set**: propose (Draft, 15 min, before/after per row), apply (one transaction, each row only if it still equals `before`), undo (only if it still equals `after`). Size limit counts changed rows (`Ui` 50,000, `Mcp` 2,000). A preview never writes. Merges are not undoable. S9 passes origin `Mcp` to the same requests.
- **Rules**: JSON DSL, regex is `NonBacktracking` with a timeout, an IBAN is only ever its HMAC hash plus the masked form (`RuleNormalizer` hashes it before storing; `iban` in clear is rejected when stored). Audit and logs carry ids, counts and codes, never conditions, names or amounts.
- **Totals**: booked only, pending apart, one line per currency, internal transfers excluded, refunds net, tag children may overlap (say so). Use `NodeTotals`; do not sum across currencies.
- The `migrate` verb installs the default rules per family in the explicit system scope (`SeedRuleBackfill`); it is the only place besides provisioning and the sync job's tenant listing that opens that scope for this.
- A route parameter that goes into an API path must be validated (`isGuid`) in the SPA; hooks encode each segment.

## MCP server (S9)

Details in [docs/mcp.md](docs/mcp.md) and ADRs [0014](docs/decisions/0014-mcp-audience-isolation.md), [0015](docs/decisions/0015-mcp-tenant-binding-at-consent.md), [0016](docs/decisions/0016-mcp-two-step-writes.md).

- **Two credentials, never mixed.** `/mcp` accepts only an OpenIddict bearer token whose audience is `<Auth:PublicOrigin>/mcp` (set in code, never from the request); `/api` and `/auth` accept only the cookie and answer `401 bearer-not-accepted` to any `Authorization` header. Do not add a route that accepts both, and do not read the audience, issuer or origin from the request.
- **The family is bound once, at consent**, from the person's session, and is the `mottainai:tenant` claim; `TenantScopeMiddleware` never falls back to a membership lookup for an MCP principal. Membership is re-proven per call and per refresh. Never derive a tenant from an e-mail or a client parameter.
- **Revocation is uncached.** `McpRequestGuardMiddleware` reads the authorisation on every call; OpenIddict's entity cache is off. Keep it that way (a cache makes "disconnect" slow on the other replica).
- **A tool needs `[McpAccess(Read|Write)]`** and the matching annotation (read ⇔ `ReadOnly`, write ⇔ `Destructive`); a tool without it fails closed, and `McpToolCatalogueTests` enforces it. Tools are thin adapters over S8 requests with `ChangeOrigin.Mcp`: no logic, no new S8 signature (only new requests). Out of scope for any tool: connectors, bank connections, keys, members, invitations, deleting data, "Sync now", merge. **The one deliberate exception is `delete_dashboard_card`**: a dashboard card is configuration (a saved filter), not data, and no movement is touched; `McpToolCatalogueTests` names it, and no other tool name may contain "delete".
- **Writes that move movements are drafts** (propose → apply → undo); the size ceiling (`Classification:MaxItemsMcp`) holds when proposing, applying and undoing. Tree edits apply at once.
- **Bank text is untrusted.** Descriptions, counterparty names, references and bank-given account names go only inside a `BankText` (`trust: "untrusted"`), never in an application field; rule names and text conditions are data too. A new tool that returns movements must use `McpMapper`.
- **Never log or audit arguments or results** of a tool; the audit row is `mcp.tool.called {origin, client, tool, outcome}`. Errors to the model are `McpRefusals` messages (add the code there: a test checks the codes the tools raise), never an exception text, header or token.
- **No token reaches the SPA.** The consent screen only learns where to navigate; `/oauth/*` and `/api/oauth/consent` query strings are redacted from traces and request logs are off.
- **Clients**: metadata-document ids only from `Mcp:AllowedMetadataHosts` (SSRF-guarded fetch: public addresses, no redirects, 5 s, 64 KB), otherwise dynamic registration; redirect URIs match exactly (loopback on any port). Budgets protect the server from strangers, never Claude's own id (`Mcp:TrustedMetadataClientIds`).
- **Certificates** `oauth-signing` and `oauth-encryption` come from Key Vault (`infra/keyvault/create-oauth-certificates.sh`, exportable: the one exception to non-exportable keys); production fails fast without them; Development and the local insecure mode use ephemeral keys; the integration factory uses ephemeral keys too.
- **Security headers and CSP** (`SecurityHeadersMiddleware`): HTML gets `script-src 'self'`, `style-src 'self'` (S11: no inline style either; do not add a `<style>` element or a library that injects one, and no nonce because the service worker precaches `index.html`), `frame-ancestors 'none'`, `form-action 'self'`; every response also gets CORP, and COOP except on the sign-in/consent chain. **The dashboard and the PWA must not add an inline script or style, or an external script or font** (images may be https: the bank logos need it) without changing the policy deliberately.
- **Each tool and prompt names the scope it needs** (`[McpAccess(Read|Write|MarketRead|InvestmentWrite)]`): the list filter reads that attribute through `McpCatalogue` (never the SDK's read-only hint), an unclassified tool is neither listed nor callable, and every write (`McpAccessRules.IsWrite`, finance or investment) spends the write quota. A new scope is added together in `McpScopes` (`All` and `Advertised`), the challenge, `scopes_supported`, `ConsentRequests`, the consent handlers and screen, and a client registered before it is handled by `UnregisteredScopeHandler` and the stale-client refresh.
- Config `Mcp:{Enabled,RefreshReuseLeeway,CallsPerMinutePerConnection,CallsPerMinutePerUser,ConcurrentCallsPerConnection,QueuedCallsPerConnection,WritesPerMinutePerConnection,WritesPerMinutePerUser,DynamicClientRetentionDays,TrustedMetadataClientIds,AllowedMetadataHosts}`. `Mcp:Enabled=false` is the kill switch (404 on `/mcp`, registration and discovery).
- Routes: `/mcp`, `/oauth/{authorize,token,revoke,register}`, `/.well-known/*`, `/api/oauth/consent`, `/api/account/connected-apps`; SPA `/consent`. `mcp`, `oauth` and `.well-known` are server prefixes: SPA routes must not start with them.

## Market data (INV-1)

Details in [docs/market-data.md](docs/market-data.md) (sources, refresh, metric definitions, how to add a source), [docs/market-data-sources.md](docs/market-data-sources.md) (what was found before building) and [ADR 0017](docs/decisions/0017-market-data-global-reference.md).

- **Global reference data, not family data.** The `market_*` tables and friends have no `tenant_id` and no `ITenantScoped` (the reflection test allowlists the `Domain.Market` namespace); they hold public instruments, never a family's holdings. Reads and writes need no tenant scope and open no system scope. Never put anything a family did (a watchlist, a holding, a search) in them.
- **Sources are pluggable and independent.** Each is behind an `Application/Market` interface with its own typed client, token bucket and health record, so one source's 429 never blocks another. Clients retry **GET only**, never log a URL (symbols and keys are in it), and parsers fail with a technical code (`schema-changed`, `rate-limited`…). Yahoo is unofficial and personal-use: it sits behind `Market:AllowPersonalUseSources`, which must be turned off before the app serves other families. Never use Trade Republic's private or authenticated API, never store its credentials, never circumvent a bot-protection layer or a captcha.
- **The scheduler only enqueues; the worker runs** (`market_refresh_runs`, S7 pattern: a unique window per kind and scope, one running run per kind and scope, a lease and an `xmin` token). History and intraday are fetched **on demand**, single-flight per instrument (`InstrumentDataLoader`), and a failing source serves the stored data with a notice, never a 500. Intraday is never prefetched and only polled while the venue is open.
- **Keys** are `Market--Finnhub--ApiKey`, `Market--Fmp--ApiKey`, `Market--OpenFigi--ApiKey` in Key Vault or user-secrets, never in the repository, `appsettings.json`, `infra/` or a workflow. A source without a key is "not configured", not a start-up failure.
- **Money and figures**: prices are `numeric(20,8)` and `decimal`; risk figures are fractions computed in the display currency (the series converted day by day with the ECB rates, never a stored figure scaled); the simulator and the metric definitions are in the doc above and are not tuned to match a screenshot.
- **Never log or trace** a symbol list, a price or an exception message from a source: ids, kinds, venue codes, source names, counts and technical codes only (events 7101–7105). Administrator actions on global data go to the log, not to `audit_log` (it is per family).
- **A stock or ETP the catalogue does not list is added by ISIN** (`POST /api/market/instruments/lookup`, an explicit click on the explorer when the search is an ISIN with no match): check digit first, OpenFIGI decides, only a common stock or an ETP is stored, source `isin-lookup` (the weekly catalogue refresh never retires it), guarded by `Market:IsinLookupsPerDay`. Never from a search or an MCP tool, and nothing about who asked is stored (docs/market-data.md section 9b).
- **Unknown stays unknown**: an unclassifiable instrument is `Other` and an administrator's issue, never guessed; a missing figure says "Sin datos" with the reason (too little history is not no data).
- **Fixtures are synthetic.** Everything under `tests/fixtures/market/` is invented and shaped like the real payloads. **Never commit a Yahoo, Trade Republic, Finnhub, FMP, Wikipedia, OpenFIGI, ECB, Xetra or Börse Frankfurt response, the reference screenshots, or their numbers** (the repository is public). Reference values for `verify-reference` live only in the git-ignored `.market-data/`.
- **Languages**: the market pages, their notices, the admin section and the market error codes are in `web/src/lib/i18n/messages/{en,es}/market.ts` and `errors.ts` like the rest of the app (the e2e runs in English). The `mottainai.market.currency` key (€ / $ choice) is in the browser's local storage and on the privacy notice. Routes: `/market`, `/market/focus` (INV-8, below), `/market/:key` (an ISIN or a seed key, validated with `isMarketKey` before any request); `/api/market`, `/api/admin/market`. `Market:Sources:*` can point every source at `e2e/scripts/fake-market.mjs`.
- The `{key}` route parameter uses the `marketkey` constraint (`MarketKeyRouteConstraint`): a route template cannot carry the regex itself without escaping every brace and bracket.

## Company accounts, home market and regions (INV-4)

Details in [docs/market-data.md](docs/market-data.md) section 13, [docs/market-data-sources.md](docs/market-data-sources.md) section 9 and [ADR 0017](docs/decisions/0017-market-data-global-reference.md).

- **A stock is priced on its home line.** `home_mic` comes from Börse Frankfurt's primary market (else the ISIN prefix; a person's value is never overwritten), the region from the home market (`HomeMarkets`), the Yahoo suffix from the same table. A symbol that is `Seed` or `Manual` is never moved; one that came from OpenFIGI on another line is moved to the home line by the nightly run, and the move resets the stored series through `InstrumentSeries.ResetAsync` (the one place that knows what to drop).
- **Fundamentals are behind `Market:AllowPersonalUseSources` exactly like prices** (lane `yahoo-fundamentals`, 12 a minute, shares Yahoo's cookie jar). Nothing is asked of Yahoo with the switch off, on demand or at night, and the page says so. Official bulk sources (INV-5) fill the same tables with their own `source`.
- **A past year is never overwritten.** `market_fundamental_years` is versioned: a changed value supersedes the old row and inserts a new one, an unchanged one only moves `last_confirmed_at`, a figure a later answer lacks is carried over. Every figure is nullable and a missing one is "Sin datos", never zero. Money is `numeric(18,2)`. Go through `FundamentalsStore`; do not write these rows by hand.
- **The scheduler only enqueues; the nightly run has its own time budget** (`RunTimeBudget`, because the processor has none): home symbols, market caps, then accounts ordered by results just published, never fetched, stalest. A refusal ends the phase; a failing symbol waits out `FailureBackoff`. Region and size decide the universe (`FundamentalsUniverse`); a currency with no ECB rate is an unknown cap, never guessed.
- **Classification is keys, not names**: `taxonomy.json` (embedded) is the source of truth and the SPA dictionaries must have exactly its keys (a test). Order of authority is manual, Yahoo, then SIC and Wikidata (INV-5). `yahoo-industry-map.json` is a draft until it is measured. A person's correction is never overwritten.
- **`get_fundamentals` (`market.read`)** and the `annualAccounts` block are thin adapters over `AnnualAccountsView`; the MCP answer is columnar and says whether the source is personal-use only. Logs, traces and the audit carry ids, counts and codes, never a symbol list, a figure or a company name (events 7106 and 7107).
- **Fixtures are synthetic** (`tests/fixtures/market/yahoo-fundamentals/`); `.market-data/` holds raw answers from the measurements and is never committed.

## Official accounts (INV-5)

Details in [docs/market-data.md](docs/market-data.md) sections 14 (SEC) and 15 (ESEF, Wikidata) and [ADR 0017](docs/decisions/0017-market-data-global-reference.md).

- **Official accounts belong to a company** (`official_companies`, global), not to an instrument: `market_fundamental_years` has a nullable `instrument_id` XOR a nullable `company_id` (a check says exactly one). An instrument reads its company's rows through `official_company_id`; the official source wins per fiscal year (`AccountSources.Preference`). **Never create an instrument from a bulk list**: a company with no instrument is stored and not ranked.
- **Every official row says when it was published** (`filed_on`, `accession`, `form`, `date_basis`) and every version is kept; the builder replays facts filing by filing. Go through `OfficialAccountsStore`; do not write these rows by hand. Fiscal year is `FiscalYears.Of(period end)`, never the SEC's `fy`/`fp`; a missing figure is missing, a zero is only inferred when the statement it belongs to is present, and it is flagged.
- **Only the `Sec` job calls the SEC**: no on-demand fetch, GET only, lane 480 a minute, one run of a kind at a time. `Market:Sec:UserAgent` (`Market--Sec--UserAgent`, must carry a mailbox) is a secret: never in the repository, a log, a trace or a message. The bulk `companyfacts.zip` is read by `Range`, never written to disk by default.
- **ESEF (part B)**: only the `Esef` job calls `filings.xbrl.org` (GET only, lane `xbrl-org`, one report at a time through `PooledBody`, never to disk, URLs only through `EsefUrls`); stocks are linked to a company by **LEI only** and no instrument is created from the register; the IFRS map is `ifrs-concepts.json` and a company extension is never guessed (`esef-extension-map.json` is filled by a person); the date is `published` else the conservative `date-added`; the store skips a version identical to the previous one (a report repeats the prior year). Germany and Switzerland are not on the register until ESAP: they stay on Yahoo. Wikidata is the lowest classification authority and never replaces manual, Yahoo or SIC. Events 7114–7118: ids, counts and codes only; fixtures and the e2e register are invented.
- **Report text is third-party text**: `filing_sections` is plain text, never rendered or executed, and travels only inside `FilingText` (`trust: "untrusted"`); application fields name sections with fixed labels, never the report's own heading. Logs, traces and the audit carry ids, counts and codes only (events 7110–7113); fixtures under `tests/fixtures/fundamentals/sec/` and the e2e fake are invented.

## Investment analyses (INV-2)

Details in [docs/market-data.md](docs/market-data.md) section 12, [docs/mcp.md](docs/mcp.md) and [ADR 0018](docs/decisions/0018-mcp-direct-save-of-analyses.md).

- **The app calls no model.** Claude, over MCP, reads market information (`market.read`: `search_instruments`, `get_instrument`, `get_price_history`, `simulate_investment`, `get_saved_analysis`, thin adapters over the INV-1 handlers) and may save its analysis (`investment.write`, only together with `market.read`: `save_instrument_analysis`). **No SPA endpoint creates an analysis.**
- **A saved analysis is family data** (`instrument_analyses`, tenant filter, soft delete filtered explicitly in each query, never a second global filter), a direct save and not a draft (ADR 0018). The schema is fixed and versioned (`AnalysisSchema`): **no verdict fields**, unknown fields refused. The server stamps the context from stored data; the client supplies none of it.
- **No investment tool or prompt reads bank data**; a test records the SQL and fails on a bank or classification table. Third-party text (`externalText`) and earlier analyses (`savedText`) travel only inside an untrusted container, like `bankText`. Never log or audit analysis text, prices or symbols.
- **`analysis` is a page block** for every asset class, so `blocks` stays the single list. Analysis text is rendered by `PlainMarkdown` (React elements from text), never as HTML.

## The weekly funnel (INV-6)

Details in [docs/funnel.md](docs/funnel.md) (stages, formulas, parameters, views, movements, run, retention) and [ADR 0017](docs/decisions/0017-market-data-global-reference.md).

- **A pure engine, a job that reads stored data only.** `FunnelEngine` (`Application/Market/Funnel`) takes plain values and gives the same result for the same input: the as-of is the run's window (never the clock), everything is sorted by instrument key, every sort ends on the key and roots are decimal Newton iterations. **No price history enters a rule**: past performance never scores. `FunnelJob` calls no source, runs Monday 06:00 Madrid in the existing `MarketScheduler` and publishes one **immutable snapshot** (`funnel_runs`, `funnel_evaluations`, `funnel_metrics`, `focus_changes`: global, append-only, `UPDATE`/`DELETE` revoked by `AppRoleGrants`) in one transaction; its refresh-run id is unique so a retry publishes nothing twice. Only `funnel_metrics` may be deleted (the last 26 runs keep them).
- **US and Europe only** (`Market:Funnel:Regions`, empty means those two; the binder appends to a default array, so there is no default in the options). Widening is a setting once `/admin` shows the coverage. The other regions' views exist and are empty.
- **Every adaptation to Yahoo's gaps is labelled in `metrics`** (4 years, so free cash flow 3 of 4; EBITDA from operating income plus depreciation; shares outstanding for diluted; earnings from net income over shares; the sector's current P/E when a stock has no history of its own). Do not "improve" a figure silently: a missing one is `Data`, never zero.
- **`Data` and `Filter` are different** (a missing figure against a failed rule) and the stored rule names (`fcf-positive`, `net-debt-ebitda`, `dilution`, `stale-price`…) are what the movements, `/admin` and the SPA dictionary key on.
- **A parameter change is recorded** (`params_hash`, `params_version`) and **every movement of the run that follows carries reason `Params`**. Any new number goes into `FunnelParameters`, its `Canonical()` and docs/funnel.md.
- **Names**: "En el foco", "rango de valoración", "puntuación". Never "recommended", "buy" or "target" in a field, a tool description or a text (tests grep the API and MCP answers). The valuation range is a range from fixed rules, not a forecast; the implied return uses the **undiscounted** base value.
- **Tools** `get_funnel_status`, `get_valuation`, `get_focus_list`, `get_focus_changes`, `compare_with_sector` (`market.read`, never open-world, thin adapters over the handlers the API uses). Scopes are parsed by `FocusScope.TryParse` only (a scope reaches no query or row unparsed). Log events 7108 and 7109: ids, counts and codes.

## Warning checks (INV-7)

Details in [docs/checks.md](docs/checks.md) (every check, formula and threshold, run, API, the values to confirm) and [ADR 0017](docs/decisions/0017-market-data-global-reference.md).

- **Never a verdict.** Short sentences with ✅ / ⚠️ / ⛔ / ⓘ under five questions (expensive, good business, debt, risk, data), each with its figure, threshold, date and source. No overall grade, colour or label, no colour on the company's name; the summary is counts only ("3 alerts · 2 warnings · 6 fine"). Never "buy", "recommended", "suitable" or "signal" in a field, a text, a tool description or a prompt (tests grep the API and MCP answers and the dictionaries).
- **A pure engine over stored data.** `CheckEngine.Evaluate(input, parameters, fx, asOf)` (`Application/Market/Checks`): no clock, no I/O, no source call; the as-of is the run's window. A result is a level, a reason code and facts (`Figures`, `Labels`, `Notes`), **never a text**: the sentences are in `web/src/lib/i18n/messages/{en,es}/marketChecks.ts`, and the server has English only for MCP (`CheckTexts`). A new check is added together in `CheckKeys`, the engine, the dictionaries (a test compares the keys) and docs/checks.md.
- **No data is never green**: `NoData` ("Sin datos", with its reason) and `NotApplicable` (banks and insurers on debt, free cash flow, payout and margin trend) are not results and are counted apart. Do not "improve" a missing figure.
- **Thresholds are `Market:Checks:*` (`CheckParameters`), a record apart from `FunnelParameters`** with their own hash and version; never add them to the funnel's, which would stamp `Params` on every movement. A new number goes into `CheckParameters`, its `Canonical()` and docs/checks.md. The risk-free reference is `check_reference_rates`, set by a platform administrator in `/admin` (logged, not audited) and stored with each run.
- **The funnel job queues the `Checks` run** after publishing (and it runs nightly at 23:30 Madrid); `CheckStore` writes only changed rows through tracked EF, and `check_runs`, `instrument_check_changes` and `check_reference_rates` are append-only (`AppRoleGrants`). Global tables, no `tenant_id` (ADR 0017); no family data enters them.
- **Trading hours are their own table** (`TradingHours`, `Market:TradingHours:{MIC}`), never `ExchangeSchedules`, which would create end-of-day windows and Yahoo calls. "Before you place an order" is computed live; there is no "available at your broker" line.
- **History warm-up** (`Market:Checks:HistoryWarmupPerRun`) is a bounded phase of the nightly `Warmup` job and only runs with `Market:AllowPersonalUseSources` on.
- **Logs, traces and the audit** carry ids, counts and codes (events 7119–7122), never a symbol, a company name or a figure. `get_checks` and `explain_checks` (`market.read`) are thin adapters, read no bank data and save nothing.

## "En el foco", the funnel block and the explorer's filters (INV-8)

Details in [docs/funnel.md](docs/funnel.md) section 13 and [docs/market-data.md](docs/market-data.md) section 6. Mostly frontend over the INV-6/7 API.

- **Page `/market/focus`** (tabs "Explorar | En el foco"; a static route before `/market/:key`, and `focus` is not a seed key). Scope, week (`run`, a GUID, validated with `isGuid`) and the two check filters live in the address; the scope goes through `lib/focus-scope.ts`, which mirrors `FocusScope.TryParse` so a hand-edited address never reaches a request. One request per list (`/focus`, `/focus/changes`, `/runs`); never an N+1.
- **Sentences come from the run, not from the page.** `GET /focus` and `/instruments/{key}/funnel` carry `data` (`rankedRegions` resolved on the server, the parameters a sentence quotes, the data dates per region). Every rule code of `FunnelEngine` and every valuation reason has a sentence in `pages/market/focus/reasons.ts` and `marketFocus.ts` in both languages; a test reads the codes from the engine's source, so a new rule fails until it is written. Never hard-code US and Europe or a threshold in the SPA.
- **Neutral by design.** No green or red on companies, ranks or valuation (`ValuationBar` is grey); the only colour is the checks' own icons. Never "recommended", "buy", "target" or "signal" in a text (the walker over `t.market.focus` fails on them; only the exact negations "not a recommendation" and "not a target price" are allowed).
- **The family's analysis mark is the only family data in a focus row** and it is loaded only for the app's page (`GetFocusList.WithAnalysisMarks`, one shared loader `AnalysisMarks`); MCP's investment tools never read a family table (a test records the SQL).
- **Offline**: the last list that loaded is kept in `localStorage` (public data, no analysis marks, cleared on sign-out, on the privacy notice) and shown with its date when the device is offline: by the page when its request cannot be made, and by `OfflinePage` when the app is reopened with no connection (the auth gate stays: only that public list is shown). The service worker still caches no `/api`.
- **Explorer filters** (`region`, `sector`, `industry`, `inFocus`, with `noAlerts`/`noDebtAlerts`) apply before the counts, narrow to stocks and live in the address. "In focus" is the latest run's global list built with `FocusLists.Build` (with the cap per sector), cached per run id (`GlobalFocus`); it is never `global_rank <= 30`.
- The Docker web stage copies only `web/`: app code cannot import `taxonomy.json`; `lib/market-taxonomy.ts` holds the sector of each industry and its test compares it with the server's file.
- e2e: `tests/market2-focus.spec.ts` seeds two runs by SQL (`tests/funnel-seed.ts`, `pg`) and removes them at the end; it must sort after `market.spec.ts`, which expects the funnel not to have run.

## The long-term checklist (INV-7b)

Details in [docs/checks.md](docs/checks.md) section 15 and [ADR 0018](docs/decisions/0018-mcp-direct-save-of-analyses.md) (addendum). A professional's method on the stock page: more checks, an initial screen of nine criteria and thirteen questions. **Never a verdict**: no overall mark, grade or label.

- **A criterion of the initial screen is never a check level.** It is stored apart (`instrument_screens`, global), is not in `CheckSummary` and never hides a stock from "no alerts"; a criterion without data is never met, and the four counts add up to nine. "Meets the initial screen" in the explorer means all nine criteria met (banks and insurers, with criteria that do not apply, never pass).
- **A new check is added in one go**: `CheckKeys` (and `QuestionOf`), the engine (`GrowthChecks`, `ReturnChecks`, `CheckEngine`), `CheckTexts`, both SPA dictionaries (`marketChecks.ts`, a test compares the keys), the parameters in `CheckParameters` and its `Canonical()`, and docs/checks.md. The question `growth` is serialised by name.
- **Growth is a decimal CAGR** over up to five years with at least three between its points (`DecimalMath.Root`, never `Math.Pow`); a starting point that is not positive has no rate (`NoData`), never an invented one. ROE over equity that is not positive is `NoData`. ROIC uses the company's own tax rate when pre-tax income and tax are stored and otherwise a 25 % rate **labelled `notional-tax`**. PEG has no forecast source: information only, labelled `trailing`.
- **The funnel is untouched** (`FunnelEngine`, `FunnelParameters`): the checks' thresholds are their own record.
- **Analysis schema version 2** is a superset of version 1: five optional text sections (`businessModel`, `moat`, `growthRunway`, `capitalAllocation`, `risks`) each with an optional mark (`evidence`, `concern`, `unclear`) in its own plain-string section; a mark needs its text. Questions 1 and 13 of the checklist are the person's: Claude never answers them and the page stores nothing about them. Claude's text on the page is rendered by `PlainMarkdown`.
- **Fixtures are synthetic** as always; the two new figures (`pretax_income`, `income_tax_expense`) are filled by the SEC and ESEF jobs after the migration makes them read again, and by Yahoo with names that are not measured yet.

## Dashboard and PWA (S10)

Details in [docs/dashboard.md](docs/dashboard.md) (metric definitions, views, endpoints) and [docs/backlog.md](docs/backlog.md).

- **Income and spending come from the category kind**, never from the sign alone: income categories plus uncategorised credits; expense and refund categories plus uncategorised debits (a refund reduces spending); savings are neither; internal transfers are out. The uncategorised part (no category, or the family's "uncategorised" node) is one part everywhere. Booked only, one block per currency, pending apart ([0010](docs/decisions/0010-pending-in-totals.md)). The rules live in `Application/Dashboard` (`CashflowTree`, `Cashflow`); a view that needs a total reuses them, it does not re-derive it. Transfers between the family's own accounts reach `InternalTransfer` through the own-IBAN rule or, when the bank gives no counterparty IBAN, through `TransferPairing` (classification.md section 3); do not add a name-based special case to the totals.
- **"Today" is the family's date, not UTC's**: `tenants.time_zone` (IANA, default `Europe/Madrid`), read through `TenantToday` on the server and `useToday()`/`todayIn(zone)` in the SPA (the zone comes in `/auth/me`). A handler that needs the current date must not use `clock.GetUtcNow().UtcDateTime`.
- **The period and the holder are in the address** (`?p=`, `?h=` member id or `joint`), read through `useDashboardFilters`; the holder is never "me". A person is their *share* of each account; joint is the shared accounts in full (`JointOnly`, additive on `TotalsScope` and `TransactionFilter`). Never combine them.
- **Every comparison is an arrow with a signed percentage** (`ChangeBadge`), never a ratio ("110 % of usual" reads as growth). While a period runs, "the usual" is pro-rated to the days gone by (`DashboardPeriods.ElapsedFraction`; `average.toDate`, `averageToDate`). **Every breakdown shows its total and what its listed parts leave out as one more row** ("Other categories"), so the parts add up.
- **The nature filter** (`nature=fixed|essential|discretionary|variable|unassigned`) has one definition, `NatureFilters.Matches` (spending bucket only; income, transfer and saving categories never match), shared by the split, the explorer and the movement list. **Where did the money go** (`GetMoneyFlow`) ends in the signed sum of every booked movement of the period; its lines are named after tree nodes, never in code. `AmountRow` carries `MovementType` for the own-accounts line.
- **Dashboard cards** (`dashboard_cards`, `dashboard_card_rows`, docs/dashboard.md section 3b) are the family's saved filters, shared by every member, edited in the app and over MCP. Totals are computed through `TotalsQuery`, never stored; every reference is a composite foreign key with `tenant_id`; nothing cascades, so a delete removes the rows first; a merge repoints the rows; audit rows carry ids, origin and counts, never titles or labels. Max 20 cards, 12 rows each. Bank text (a biggest movement's description or counterparty) is shown as plain text only.
- **Charts**: Recharts through `ChartContainer` with `config={{}}` (no injected `<style>`), always inside `ChartFigure` (title, one-sentence summary, text legend, table of the same numbers). **A line's dots take the line's colour** (`dot`/`activeDot` with an explicit `fill`): Recharts paints them white by default, which cuts the line. Colours come from `lib/colors.ts` (the family's colour, or a slot of the validated palette), never a colour as the only cue. Money out is plotted positive; tables of movements keep the bank's sign.
- **Totals with every segmentation**: a view that splits a quantity into parts (categories, nature, types, holders) always shows the total the parts belong to, and what the listed parts leave out appears as one more row ("Other categories"), so the parts always add up to the total.
- **PWA**: the service worker still caches only the shell. Do not add `runtimeCaching`; the dashboard e2e fails on any `/api`, `/auth` or `/banking` entry in the caches.
- **Languages (English and Spanish)**: every user-visible string, `aria-label`, `title` and `placeholder` goes through the dictionaries of `web/src/lib/i18n` (`useT()`; `es` is typed with `Messages`, so the build fails on a missing key; texts with numbers or plurals are functions). Never keep a text in a module-level constant. Family data (category, tag and account names, bank text) is not translated. Amounts and `dd/mm/yyyy` dates stay es-ES in both languages. The language is the person's stored choice, else the browser's, else English; auto-detection stores nothing, and the keys kept in `localStorage` are `mottainai.lang`, the market's currency choice and, since INV-8, the last list of "En el foco" the person loaded (`mottainai.market.focus.last`: public market data, never the family's analysis marks, removed on sign-out). Anything else kept in the browser must be added to the privacy notice. Details in [docs/dashboard.md](docs/dashboard.md) section 5b.
- **Web tests**: `cd web && npm test` (vitest, Testing Library); `e2e/tests/zz-dashboard.spec.ts` runs axe on every view (no serious or critical violation) and sorts after the specs whose data it reuses.

## Imported credit cards

Details in [docs/credit-cards.md](docs/credit-cards.md) and [ADR 0019](docs/decisions/0019-imported-card-statements.md).

- **A card is a `bank_accounts` row with no connection** (`bank_connection_id` null, source `FileImport` rows), billed to a settlement account. `BankConnectionId` is therefore nullable.
- **A card bill leaves the totals through `transactions.card_account_id`, never by reclassifying it.** `TotalsQuery` always excludes linked rows; a total that does not go through it must filter `CardAccountId == null`. The account's cash figures (balance, account summary) keep it.
- **Bills stop counting from a date** (`charges_ignored_from`), uploaded or not; `BillingCycleMatcher` only proposes dates and reports what does not add up. Do not make it decide what counts.
- **Debit card exports are refused** (their purchases are already in the account). Unknown layouts and states are refused, never guessed.
- A statement is read in memory and never stored or logged; audit rows carry ids and counts. **Never commit a real statement** (`tests/fixtures/cards/` is invented).

## Coding conventions

- **One class per file**, file name = type name. Handlers in `X.Handler.cs`.
- Namespaces mirror folders. File-scoped namespaces. Private fields `_camelCase`.
- Nullable reference types on; **warnings are errors**; analyzers on (`Directory.Build.props`, `.editorconfig`).
  Fix warnings, do not suppress them; a targeted `NoWarn` needs a reason in a comment.
- NuGet versions live only in `Directory.Packages.props` (central package management).
- Comments explain *why*, not *what*. Keep them short.
- Frontend: TypeScript strict, functional components, the `@/` alias for `src/`, shadcn/ui primitives in
  `src/components/ui`, data hooks in `src/hooks/data`, pages in `src/pages/{area}`.

## Testing

- xUnit v3 + Shouldly (+ NSubstitute when a real collaborator is impractical). Tests mirror the source folders.
- `tests/Mottainai.UnitTests`: no I/O.
- `tests/Mottainai.IntegrationTests`: `WebApplicationFactory<Program>` against the real host. Tests that need a
  database use the Testcontainers PostgreSQL fixture and carry `[Trait("Category", "Integration")]`.
  The container is an assembly fixture and **every test class runs in parallel with the others** (one class is one xUnit collection; there is no `[Collection]` to add):
  a class gets its own database, so it must not use static state, fixed ports or fixed file names. A class that listens to process-wide telemetry
  (`MeterListener`, `ActivityListener`) or times something goes in `[Collection(SerialCollectionDefinition.Name)]`. CI splits the integration tests into
  shards by namespace (`ci.yml`, `backend-integration`); the last shard takes whatever the others do not name.
- Connection strings reach the host through `UseSetting("ConnectionStrings:mottainaidb", ...)`. The host needs `Iban:HmacKey` (the factory sets a throwaway one).
- Database tests: `TestDatabase.CreateAsync` gives each test class its own migrated database in the shared container; `TwoFamiliesTestBase` seeds two
  tenants with a row in every table. Write against the real context under `AsTenant`/`AsSystem`.
- `e2e/`: Playwright (Chromium) against the real host, an ephemeral PostgreSQL and a mock OIDC provider, never real Google or Microsoft. CI job `e2e`.
- Every tenant-scoped feature needs a test proving there is no cross-tenant leakage (the reflection test in `TenantIsolationTests` covers new entities
  automatically, and fails for an entity that is neither tenant-scoped nor on its allowlist).

## Git

Conventional Commits (`feat`, `fix`, `docs`, `test`, `build`, `ci`, `refactor`, `chore`), small logical commits. The
IBERANT `iberant-git-nor002` skill describes the exact format (Spanish descriptions, `Refs:` footer).
Never put a Claude session URL in commit messages or PR descriptions.
