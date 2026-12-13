# Mottainai

> **もったいない** (*mottainai*): the feeling of regret when something valuable goes to waste.

Most families have no idea where their money quietly leaks: the home insurance that creeps up every year, the
subscription nobody uses, the fee that was never questioned. Mottainai pulls the accounts and cards of **everyone in the
family** into one place, separates real income and spending from transfers between your own accounts, groups spending
by type, and shows **how each expense evolves over time**, so you can decide where to cut.

It is a self-hosted, multi-tenant **PWA** that runs in your own Azure subscription. The data goes nowhere except to
your bank (through [Enable Banking](https://enablebanking.com), PSD2 account information) and to your own Azure resources.

## Status

Milestone 1 is under construction, in 12 sessions. **S1 (local scaffolding) is done; S2 (Azure infrastructure and CI/CD) is live on its public hostname and its pipeline deploys `main`; S3 (data model and multi-tenancy), S4 (sign-in with Google and Microsoft, family tenant, invitations), S5 (Enable Banking client) and S6 (connectors, bank connection, first import) are implemented and tested locally, and none has run in Azure or against a real bank yet (see [docs/infra.md](docs/infra.md) and [docs/guia-conectores.md](docs/guia-conectores.md)); S7 (scheduled, robust sync) is in progress.**

| Milestone | Outcome | State |
|---|---|---|
| **M1** | Deployed and operable from Claude: PWA on Azure, Google and Microsoft sign-in for two users, N Enable Banking connectors, full history plus twice-daily sync, hierarchical categories and tags with a rules engine, an MCP server for Claude, basic dashboard | In progress (S1, S2 done; S3 to S6 implemented locally; S7 in progress; S8 to S11 planned) |
| M2 | Complete, clean data: file imports (5 years, cards), paired transfers, review inbox (the rules engine moved to M1) | Planned |
| M3 | Evolution and analysis: multi-year tracking (insurance, property tax), per-category trends, inflation | Planned |
| M4 | Savings opportunities in €/year, push alerts, AI | Planned |

The session plan is in [docs/milestone-1-sessions.md](docs/milestone-1-sessions.md).

## Quick start

**Prerequisites**

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js](https://nodejs.org) 22 or newer (and npm)
- A Docker-compatible runtime: [OrbStack](https://orbstack.dev) (recommended on macOS) or Docker Desktop
- The .NET HTTPS development certificate, trusted once: `dotnet dev-certs https --trust`
- Optional: the [Aspire CLI](https://aspire.dev) to use `aspire run`

**Run everything with one command**

```bash
dotnet run --project src/Mottainai.AppHost
# or, with the Aspire CLI installed:
aspire run
```

This starts PostgreSQL in a container, applies the database migrations (a one-shot `migrate` step, the same verb the pipeline runs
in Azure), then the API and the React app (with hot reload), and prints a link to the Aspire dashboard (logs, traces, metrics). The
first run installs the frontend dependencies. Locally the IBAN hashing key is a throwaway value in `appsettings.Development.json`.

| What | URL |
|---|---|
| **The app in development** (Vite, hot reload; proxies `/api`, `/auth` and `/banking` to the API) | http://localhost:5273 |
| Mock Google and Microsoft sign-in (a container, interactive login) | http://localhost:8090/google and http://localhost:8090/microsoft |
| API health check | https://localhost:7443/api/health |
| Bank redirect placeholder (Development only) | https://localhost:7443/banking/callback |
| Aspire dashboard | https://localhost:17443 |
| PostgreSQL | `localhost:5433` (user `postgres`, dev-only password in `src/Mottainai.AppHost/appsettings.json`) |

**Signing in locally.** The AppHost starts a mock OpenID Connect provider and points both providers at it, so no Google or Microsoft client is needed. Open
http://localhost:5273, pick Google, type any subject and, in the claims box, `{"email": "dev-admin@mottainai.local", "email_verified": true, "name": "Dev Admin"}`.
That e-mail is nominated as the platform administrator in the AppHost; at `/admin` it creates a family and invites its members. To try the real providers, set `Auth:Google:*` and `Auth:Microsoft:*` with
`dotnet user-secrets --project src/Mottainai.Web` and an `Auth:PublicOrigin` of `http://localhost:5273`; never commit them.

In development the SPA is served by Vite (5273); the API on 7443 serves the SPA only from a build copied into its
`wwwroot` (what production does), so `https://localhost:7443/` itself is a 404 under the AppHost. To try the
production shape locally:

```bash
(cd web && npm ci && npm run build) && cp -R web/dist/. src/Mottainai.Web/wwwroot/
ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://127.0.0.1:5099 \
  ConnectionStrings__mottainaidb="Host=localhost;Port=5433;Username=postgres;Password=<dev password>;Database=mottainaidb" \
  Iban__HmacKey="$(openssl rand -base64 32)" \
  dotnet run --project src/Mottainai.Web --no-launch-profile
# remove the copied files afterwards (they are git-ignored): find src/Mottainai.Web/wwwroot -mindepth 1 ! -name .gitkeep -delete
```

> **The port is part of the contract.** `https://localhost:7443/banking/callback` is registered as an allowed redirect
> URL in Enable Banking, which matches it exactly. Do not change it.

**Your local data survives.** The PostgreSQL container is persistent (`mottainai-postgres`, volume `mottainai-pgdata`).
It outlives AppHost restarts, branch switches and git worktrees, and is shared by every checkout, so only one checkout
can run the AppHost at a time. To start from a clean database:

```bash
docker rm -f mottainai-postgres && docker volume rm mottainai-pgdata
```

## Tests and checks

```bash
dotnet build                                       # warnings are errors
dotnet test                                        # unit + integration (integration needs Docker)
dotnet test --filter "Category!=Integration"       # skip the tests that start a database container

cd web
npm ci
npm run lint && npm run build && npm run format:check
```

Browser tests (Playwright, Chromium) run the whole sign-in against an ephemeral PostgreSQL and the mock provider; they need Docker and `openssl`:

```bash
cd e2e
npm ci && npx playwright install chromium
npx playwright test
```

### Security hooks

Git hooks (Lefthook, [lefthook.yml](lefthook.yml)) block secrets and bank data before they leave the machine.
One-time setup per machine (the hooks live in the shared `.git/hooks`, so every worktree is covered):

```bash
brew install lefthook gitleaks semgrep
lefthook install
```

- **pre-commit**: gitleaks on the staged changes, and a check that no staged path is under `.spike-data/` or is a key or
  certificate (`*.pem`, `*.key`, `*.crt`, `*.pfx`, `*.p12`), even when added with `git add -f`.
- **pre-push**: gitleaks over the whole history, semgrep (`p/csharp`, `p/typescript`, `p/react`, `p/secrets`),
  `dotnet build`, the unit tests, and the web lint and format check when `web/` changed.

## How it is built

```
                 Browser / PWA (React, service worker caches only the app shell)
                              │ HTTPS, same origin (no CORS, cookie session)
                              ▼
   ┌───────────────────── Mottainai.Web (ASP.NET Core, .NET 10) ─────────────────────┐
   │  /            static SPA            /api/*  controllers ──► IMediator (DispatchR) │
   │  /banking/callback  bank redirect            │                                    │
   │                                       Application (use cases)                     │
   │  Domain · Application · Infrastructure        │                                   │
   │  (folders, one project)                Infrastructure ──► PostgreSQL              │
   └───────────────────────────────────────────────────────────────────────────────────┘
                              │ (later) HTTPS
                              ▼
                       Enable Banking ──► your banks (PSD2)
```

- **Backend**: ASP.NET Core 10, one project with Domain / Application / Infrastructure folders, CQRS with DispatchR.
- **Frontend**: Vite, React, TypeScript, Tailwind CSS, shadcn/ui, TanStack Query, React Router, `vite-plugin-pwa`.
- **Data**: PostgreSQL (`jsonb` for raw bank payloads), EF Core; tenant isolation in layers ([docs/decisions/](docs/decisions/)).
- **Local orchestration**: .NET Aspire (`src/Mottainai.AppHost`).
- **Azure**: Container Apps, private PostgreSQL and Key Vault, defined as Bicep in `infra/` and deployed with `azd` and GitHub Actions when a Release Please pull request is merged: see [docs/infra.md](docs/infra.md).
- **Background sync**: hosted services inside the web app: the import worker (S6) and the sync scheduler (S7).

More detail: [docs/architecture.md](docs/architecture.md).

## Repository layout

```
src/
  Mottainai.AppHost/          Aspire orchestration for local development
  Mottainai.ServiceDefaults/  OpenTelemetry, health checks, resilience, service discovery
  Mottainai.Web/              the API and host of the SPA (Domain, Application, Infrastructure folders)
tests/
  Mottainai.UnitTests/
  Mottainai.IntegrationTests/ WebApplicationFactory + Testcontainers
web/                          the React app
e2e/                          Playwright tests against a mock OIDC provider (CI job `e2e`)
docs/                         architecture and the session plan
```

## Contributing

Read [CLAUDE.md](CLAUDE.md) for the conventions (money as `decimal`, tenant isolation, no financial data in logs, one
class per file). Commits follow Conventional Commits.

## License

[GNU Affero General Public License v3.0](LICENSE).
