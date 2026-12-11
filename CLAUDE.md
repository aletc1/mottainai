# CLAUDE.md

Guidance for Claude Code (and humans) working in this repository.

## Project overview

Mottainai is a multi-tenant family finance aggregator: a PWA (React) served by an ASP.NET Core 10 API, PostgreSQL for
data, Enable Banking (PSD2 AIS) for bank data, Azure for hosting. One tenant is one family; every member sees all of the
tenant's data. See [README.md](README.md) and [docs/architecture.md](docs/architecture.md).

**Session plan**: [docs/milestone-1-sessions.md](docs/milestone-1-sessions.md). Work is done one session at a time
(S1, S1b, S2…S9). **S1 (scaffolding) is done; S1b (Enable Banking spike) is done for the sandbox, and its real-bank run is deferred until after S3 and S4; S2 (Azure infrastructure and CI/CD) is deployed once by hand and live on its public hostname through the shared Front Door; the pipeline's first run on `main` is pending** (see [docs/infra.md](docs/infra.md)). Do only the session you were asked to do; the later ones (auth, data
model, banking, sync) must not leak into earlier ones.

## Core invariants

These take precedence over everything else in this file.

1. **Don't assume. Don't hide confusion. Surface tradeoffs.** If something is ambiguous or has meaningful
   alternatives, say so before proceeding.
2. **Minimum code that solves the problem. Nothing speculative.** No extra abstractions or future-proofing.
3. **Touch only what you must.** Scope changes tightly; clean up only your own mess.
4. **Define success criteria and verify them.** Build, test or observe the behaviour before reporting done.
5. **Money is `decimal`, never `float`/`double`.** In PostgreSQL: `numeric(18,2)`.
6. **`tenant_id` on every business table** (from S3) and a global EF Core filter. Never query across tenants.
7. **No financial data in logs or telemetry**: no amounts, IBANs, transaction descriptions or counterparty names. Log
   technical IDs only. Health responses report statuses only, never exception text. The bank redirect
   (`/banking/callback`) carries a one-time authorisation code and the `state` in its query string: request logs are
   off (`Microsoft.AspNetCore: Warning` in `appsettings.json`) and the trace tag `url.query` is redacted for that path
   (`ServiceDefaults`). Keep both when S6 turns the callback into the real flow.
8. **No secrets in the repository.** Enable Banking private keys never touch the repo, the database, logs or the
   frontend (`*.pem`, `*.key` are git-ignored). Dev-only throwaway values are the only exception.
9. **The service worker caches only the app shell.** `/api` responses are never cached, and navigations to server routes
   (`/api`, `/banking`, `/health`, `/alive`) bypass the shell fallback. Do not add `runtimeCaching`.
10. **Port 7443 is frozen.** `https://localhost:7443/banking/callback` is registered in Enable Banking, which matches it
    exactly.
11. **Azure stays private and secret-free** (see "Azure deployment"). PostgreSQL has no public endpoint and no firewall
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

# Azure (S2): infra/ is Bicep, azd provisions it; details and manual steps in docs/infra.md
infra/bootstrap/bootstrap.sh                       # once: resource group, identities, Entra group, OIDC, GitHub environment
azd env new prod --subscription <id> --location spaincentral   # then azd env set ... (docs/infra.md section 3)
azd up                                             # provision (+ caj-dbinit) and deploy; CI does the same on every push to main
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

Background work will run as **Quartz.NET jobs inside Web** (S7), not as a separate Job, so the Azure Container App must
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

### Routing rules

- Server routes (`/api/*`, `/banking/*`) are always mapped, so an unknown one is a real 404 and never falls through to
  the SPA. Everything else unmatched is a client route and gets `index.html`.
- `/banking/callback` and `/dev/*` exist only in Development (404 elsewhere); S6 turns the callback into the real flow.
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
  password. Anything that must run as a database administrator runs inside the VNet (`caj-dbinit`; S3 migrations go beside it
  at the marked step in `deploy.yml`), never from a laptop or a runner.
- **Least privilege**: each role is assigned on one resource. The only roles the app has are `AcrPull`, Key Vault
  `Crypto User` and `Secrets User`, and `Monitoring Metrics Publisher`. A new role needs a reason in the PR and an update to
  `docs/infra.md`, the roles table and the conditioned role in `infra/bootstrap/bootstrap.sh`.
- **Every resource is tagged** (`app`, `env`, `owner`) and named `<abbreviation>-mottainai-<env>` (see `infra/main.bicep`).
- `ca-web` keeps `minReplicas >= 1` (Quartz, S7). Probes: start-up and readiness on `/api/health`, liveness on TCP.
- Production is HTTPS only: the ingress redirects, the app adds HSTS behind it (forwarded headers, no
  `UseHttpsRedirection`). Pull-request workflows never sign in to Azure; only `deploy.yml`, in the `prod` environment on
  `main`, does (OIDC, no client secret). Actions are pinned by commit hash.
- Whoever can push to `main` can deploy code that runs as the app identity: review `infra/` and `.github/` accordingly.
- The public hostname is served by a **shared** Front Door (`infra/frontdoor/add-site.sh`, run by a person, section 4 of docs/infra.md). Keep its route uncached, never enable its access log, and never add WAF rules that match `/banking/callback`: the bank redirect's one-time code and `state` are in that URL's query string.

## Enable Banking spike (S1b)

Throwaway code that downloads real bank data to learn what the banks return. It is deleted in S6; only
`Infrastructure/EnableBanking` (JWT signer, raw-body client, models) is meant to be reused.

- Apps are configured with `dotnet user-secrets --project src/Mottainai.Web` under `EnableBanking:Apps:N:{Name,AppId,
  PrivateKeyPath,Environment}`; private keys live in `~/.secrets/enablebanking/`, never in the repo.
- `src/Mottainai.Web/Spike/EnableBanking`: `/dev/eb/{apps,aspsps,connect,sessions,dump}` and the callback. Raw dumps go to
  `.spike-data/` (git-ignored, real financial data: never open, print, paste or commit it).
- `dotnet run --project tools/Mottainai.SpikeTools -- analyse | anonymise | check-fixtures`: `analyse` prints aggregates
  only; `anonymise` writes commit-safe fixtures to `tests/fixtures/enablebanking/<bank>/`; `check-fixtures` runs in the hooks.
- The integration-test factory ignores user-secrets, so tests never depend on a machine's Enable Banking apps.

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
- Connection strings reach the host through `UseSetting("ConnectionStrings:mottainaidb", ...)`.
- From S3 on, every tenant-scoped feature needs a test proving there is no cross-tenant leakage.

## Git

Conventional Commits (`feat`, `fix`, `docs`, `test`, `build`, `ci`, `refactor`, `chore`), small logical commits. The
IBERANT `iberant-git-nor002` skill describes the exact format (Spanish descriptions, `Refs:` footer).
Never put a Claude session URL in commit messages or PR descriptions.
