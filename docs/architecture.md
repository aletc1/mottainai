# Architecture

Mottainai is a multi-tenant family finance aggregator delivered as a PWA on Azure. This document describes the
architecture as it is intended to be built; the **Current state** section says what exists today.

## 1. Main decisions

| Decision | Choice | Reason |
|---|---|---|
| Backend | ASP.NET Core (.NET 10 LTS), C#, **one project** (`Mottainai.Web`) | Small team, few users. Clean-architecture layers are folders and namespaces, not projects |
| Application style | **CQRS with DispatchR**: one request + one handler per use case; controllers only call `IMediator` | Same pattern as the sibling Trustalia codebase |
| Frontend | Vite + React + TypeScript + Tailwind + shadcn/ui, built as a **PWA** (`vite-plugin-pwa`) | Installable on phone and desktop |
| Frontend hosting | Served by the API itself (static files in `wwwroot`, same container) | Same origin: session cookies without CORS or browser-side tokens (BFF pattern) |
| Local orchestration | **Aspire** AppHost: PostgreSQL container, the Web project and the Vite dev server | One command, one dashboard |
| Database | PostgreSQL (Azure Database for PostgreSQL Flexible Server in Azure) | `jsonb` for raw bank payloads, good analytical SQL |
| ORM | EF Core + Npgsql (arrives in S3) | Migrations, global tenant filters |
| Background work | **Quartz.NET jobs inside Web** (arrives in S7) | One deployable instead of Web + a separate Job. Consequence: the Azure Container App must keep `minReplicas >= 1` so the scheduler fires |
| Azure hosting | Container Apps (workload profiles) in a VNet, private PostgreSQL, Key Vault, deployed from `infra/` (Bicep) with `azd` and GitHub Actions (OIDC) | See [infra.md](infra.md) |
| Secrets | Azure Key Vault + Managed Identity | One Enable Banking key per connector, preferably non-exportable |
| Observability | OpenTelemetry (ServiceDefaults) → Application Insights in Azure | |
| Authentication | ASP.NET Core Identity with passkeys and a cookie (S4) | No external IdP dependency |

## 2. Backend layout (`src/Mottainai.Web`)

```
Domain/           entities and value objects; depends on nothing
Application/      use cases: Commands/{Area}/X.cs (request) + X.Handler.cs (handler); abstractions
Infrastructure/   implementations of Application abstractions: EF Core, Enable Banking client, Key Vault
Controllers/      thin HTTP adapters; only call IMediator.Send
Views/            pure renderers (e.g. the banking callback page)
Hosting/          pipeline helpers (static files, SPA fallback)
```

Dependency rule (enforced by review, namespaces `Mottainai.Web.*`):

- `Domain` depends on nothing.
- `Application` depends on `Domain` and its own abstractions. It must not use `Infrastructure`, ASP.NET or Npgsql types.
- `Infrastructure` implements the abstractions declared in `Application`.
- `Controllers` never contain business logic.

## 3. Request flow

```
Browser ──HTTPS──► Mottainai.Web
                    ├─ /            static SPA (wwwroot), index.html fallback for client routes
                    ├─ /api/*       controllers → IMediator → handler → Infrastructure
                    ├─ /banking/callback   redirect target of Enable Banking
                    └─ /dev/*       Development-only spike endpoints (S1b)
```

- Unknown `/api/*`, `/banking/*` and `/dev/*` paths return 404 and are never answered by the SPA fallback.
- In development the Vite dev server (port 5273) proxies `/api` and `/banking` to the Web project.

## 4. Data rules (apply from S3)

- Every business table has `tenant_id`; EF Core applies a global tenant filter. Integration tests prove there is no cross-tenant leakage.
- Money is `decimal` in C# and `numeric(18,2)` in PostgreSQL, never floating point.
- IBANs are stored masked for display plus an HMAC hash for matching internal transfers.
- Raw bank payloads are kept as `jsonb` so history can be re-processed.

## 5. Security minimums

| Area | Measure |
|---|---|
| Logs | No amounts, IBANs or transaction descriptions in logs or telemetry; technical IDs only. The bank redirect's `code` and `state` are kept out of request logs and the trace `url.query` is redacted for `/banking/callback` |
| PWA | The service worker caches **only the app shell**. `/api` responses are never cached, and navigations to `/api`, `/banking`, `/health` and `/alive` bypass the shell fallback |
| Health endpoint | Reports status per check, never exception text or connection details |
| Callback | `/banking/callback` only works in Development for now; it shows counts and codes only (never the code, the state or bank data) and encodes every value |
| Spike data | Raw bank dumps go to `.spike-data/` (git-ignored). Commits are guarded by Lefthook hooks: gitleaks, semgrep, a forbidden-path check and a fixture scanner for real-looking IBANs, cards, phones, DNI/NIE, emails and names |
| Secrets | Never in the repository (`*.pem` and `*.key` are git-ignored) |
| Database network | In Azure, PostgreSQL has no public endpoint and no firewall: VNet integration with a private DNS zone, Microsoft Entra authentication only (no password), the app's role is not an administrator ([infra.md](infra.md)) |
| Transport | Azure ingress redirects HTTP to HTTPS; the app adds HSTS behind it (forwarded headers) outside Development |

## 6. Current state (S1b: sandbox done, real banks deferred; S2: Azure definitions in the repository)

What exists:

- Solution with `Mottainai.AppHost`, `Mottainai.ServiceDefaults`, `Mottainai.Web`, and the unit and integration test projects.
- `GET /api/health`: runs the registered health checks (including PostgreSQL) and returns JSON; 503 when unhealthy.
- `GET /banking/callback`: Development only (404 elsewhere); validates the signed state, exchanges the code for a session, saves it and downloads everything (spike).
- `Infrastructure/EnableBanking`: RS256 JWT signer, typed client returning raw response bodies (no retry on POST), models. Reusable in S5.
- `Spike/EnableBanking` (throwaway, deleted in S6) and `GET /dev/eb/{apps,aspsps,connect,sessions,dump}`, Development only.
- `tools/Mottainai.SpikeTools`: aggregated analysis of the dumps, fixture anonymiser and fixture scanner.
- React SPA with a home page that calls `/api/health` and renders it with shadcn components.
- A persistent local PostgreSQL container.

- S2: the root `Dockerfile` (one image with the API and the built SPA), `infra/` (Bicep for the whole Azure environment, the bootstrap script, the database-role job), `azure.yaml`, `.github/workflows` (CI on pull requests, deploy on `main` with OIDC), passwordless PostgreSQL (`Aspire.Azure.Npgsql`), the Azure Monitor exporter and HSTS behind the ingress. Deployed once by hand; see [infra.md](infra.md) for what was verified.

What does not exist yet: authentication, the data model, the real banking flow, Quartz jobs.

### Local ports (fixed on purpose)

| What | Address |
|---|---|
| Web (HTTPS, .NET dev certificate) | https://localhost:7443 |
| Web (HTTP) | http://localhost:5080 |
| Vite dev server | http://localhost:5273 |
| PostgreSQL | localhost:5433 |

`https://localhost:7443/banking/callback` is the redirect URL to register in Enable Banking. Enable Banking matches
it exactly, so the port must not change.

### Local database persistence

The PostgreSQL container is named `mottainai-postgres`, stores its data in the named volume `mottainai-pgdata`, and
is started with a persistent lifetime. It survives restarts of the AppHost, branch switches and worktrees, and is
shared by every checkout. The image major version is pinned (17) so an Aspire upgrade cannot change it under the
volume. Because the container and ports are shared, only one checkout can run the AppHost at a time.
