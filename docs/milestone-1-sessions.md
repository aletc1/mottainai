# Milestone 1 sessions

Milestone 1 delivers: PWA deployed to Azure, two users signing in with Google or Microsoft, N Enable Banking connectors, full history plus
twice-daily sync, hierarchical categories and tags with a rules engine, an MCP server so Claude can explore and reclassify the data, and a
basic dashboard. It is split into 12 sessions; each ends with code on `main` and green tests.

```
S1 Scaffolding ─► S1b Enable Banking spike ─► S2 Infra+CI/CD ─► S3 Data+tenancy ─► S4 Auth+family ─► S5 EB client
                                                                                                        │
S11 Hardening ◄─ S10 Dashboard+PWA ◄─ S9 MCP server ◄─ S8 Hierarchical classification ◄─ S7 Sync ◄─ S6 Connectors+import
```

> **Plan change (2026-12-12):** an MCP server joins M1 (S9) so Claude can search, reclassify, create rules and analyse; categories and tags become hierarchical
> (for example *Housekeeping › Salary* and *Housekeeping › Taxes*); and the rules engine moves from M2 to M1 (S8), because the MCP needs it. M1 grows from 10 to 12 sessions.
> The design of the MCP is in [mcp.md](mcp.md). The planning documents live outside this repository (Ideation); this one records what was built and what is proven.

Status legend: ✅ done · 🔄 in progress · ⏳ pending. **The ticks here are stricter than the Ideation plan's**: a session is ✅ only when what it says has run where it was meant to (the
Ideation plan ticks S1b to S6 once the code exists). Where the code exists but the proof does not, the row says so.

| Session | Result |
|---|---|
| **S1** | Local solution with HTTPS and the banking callback (✅ **done in this repo**) |
| S1b | Spike: sandbox done (findings in `docs/spike-enable-banking.md`, anonymised sandbox fixtures); **the real-bank run is deferred until after S3 (real database) and S4 (authentication)** |
| S2 | Skeleton in Azure with CI/CD, private PostgreSQL, Key Vault (✅ **done: deployed, live, and the pipeline has deployed `main`**) |
| S3 | Core schema and per-tenant isolation proven by tests (**done in the repository; the pipeline's first migration run in Azure is pending**) |
| S4 | Google and Microsoft login (OIDC, BFF), a family tenant with two users, invitations (**done in the repository; needs the provider registrations before it can run in Azure**) |
| S5 | Tested Enable Banking client (**done in the repository; its proof in Azure is pending**: re-run the bootstrap, deploy, call the diagnostic) |
| S6 | Connectors, connecting banks, first import and minimal views (**done in the repository; not ✅ until a person has connected a real bank in production and checked the import**) |
| S7 | 🔄 Scheduled and robust sync: twice a day, bank limits, pending-to-booked reconciliation, connection statuses, an attention area |
| S8 | Classification: hierarchical categories and tags, rules engine with preview, undoable change sets (**done in the repository; not ✅ until the Housekeeping scenario has run on the real history in production**, [classification.md](classification.md)) |
| S9 | 🔄 MCP server for Claude (own OAuth 2.1 server): next; the S8 handlers it calls exist (mapping in [mcp.md](mcp.md)) |
| S10 | 🔄 Dashboard with hierarchical totals, comparisons and the evolution of any node, installable PWA (**done in the repository; not ✅ until both of you have installed it on a phone in production and read the Housekeeping evolution there**, [dashboard.md](dashboard.md)) |
| S11 | ⏳ Hardening (including the MCP security review), observability and go-live |

## S1 · Scaffolding

**Goal**: a solution that runs locally with one command, over HTTPS on a fixed port.

Scope delivered:

- .NET 10 solution using Aspire: AppHost (PostgreSQL, Web, Vite), ServiceDefaults, one backend project (`Mottainai.Web`) with Domain/Application/Infrastructure folders, unit and integration tests (Testcontainers).
- Frontend in `web/`: Vite, React, TypeScript, Tailwind, shadcn/ui, router, TanStack Query, PWA that caches only the app shell.
- `GET /api/health` including PostgreSQL connectivity.
- `GET /banking/callback` placeholder (Development only).
- Fixed HTTPS port 7443 with the .NET dev certificate.
- Quality gates: `.editorconfig`, analyzers, warnings as errors, central package management, ESLint, Prettier.

Out of scope: authentication, banking, data model, Azure infrastructure.

Done when: `aspire run` (or `dotnet run --project src/Mottainai.AppHost`) starts PostgreSQL, the API and the SPA;
`https://localhost:7443/api/health` is healthy with the database connected;
`https://localhost:7443/banking/callback?code=x&state=y` shows the parameters in Development; `dotnet test` and
`npm run lint && npm run build` in `web/` pass.

## S1b · Enable Banking spike

> **Status**: the sandbox half is done. The questions that need real banks (1–6 and 8, and the production half of 7) are deferred until after S3 and S4, so that real financial data is only downloaded once the real database and authentication exist. See [spike-enable-banking.md](spike-enable-banking.md).

**Goal**: replace assumptions with data from real banks before designing the client, sync and classification.

Per person: create a Sandbox app first, then a Production app (restricted mode). Register the allowed redirect URLs
(`https://localhost:7443/banking/callback` and the final production URL). Generate the private key outside the browser
and import only the public certificate.

Questions the spike must answer, per bank:

1. How many accounts does a connector really allow, and what happens beyond the quota?
2. Do `CARD` accounts (credit cards) appear?
3. Is `merchant_category_code` present? What does `bank_transaction_code` contain? How good is `remittance_information`?
4. How much history does the first download return?
5. How do Bizum, SEPA direct debits, card purchases, card settlement and transfers between own accounts look?
6. Does connecting the same bank from two connectors invalidate the earlier session?
7. `maximum_consent_validity` of each bank.
8. Can the redirect URLs of a production app be edited afterwards?

Deliverables: the report `docs/spike-enable-banking.md` and anonymised JSON fixtures for S5–S8.

## S2 · Azure infrastructure and CI/CD

> **Status**: deployed once by hand and live on its public hostname through the shared Front Door (health and the security
> checks verified); its pipeline has deployed `main` successfully (two runs on 2026-12-11). Design, cost, manual steps and what differed from the design: [infra.md](infra.md).

**Goal**: the S1 solution in Azure, reproducibly and securely, with every push to `main` deploying.

Delivered in the repository:

- Bicep in `infra/` (hand-written, deployed by `azd` at resource-group scope): VNet with a Container Apps subnet and a subnet delegated to PostgreSQL; PostgreSQL Flexible B1ms with private access, Entra-only authentication and 14-day PITR (and none of Aspire's "allow all Azure IPs" rule); Container Apps environment with workload profiles; `ca-web` (`minReplicas = 1`, no secrets); ACR Basic without admin user; Key Vault with RBAC, purge protection and a network deny rule; Log Analytics and Application Insights (local authentication off); a monthly budget; tags on every resource.
- Identities with least-privilege roles; the app's database role is created by `caj-dbinit`, a job inside the VNet.
- One production image (root `Dockerfile`), passwordless PostgreSQL, the Azure Monitor exporter and HSTS behind the ingress.
- GitHub Actions: CI on pull requests; deploy on `main` (OIDC, environment `prod`) with a smoke test (S3 filled the step for the migrations).
- Custom domain with a managed certificate, bound once its DNS records exist.

Not in S2: `caj-sync` (sync runs inside `ca-web`, S7), migrations (S3), authentication (S4), banking (S5, S6).

Done when: a push to `main` deploys; `https://<domain>/api/health` is healthy with PostgreSQL connected; the database is not reachable from the internet.

## S3 · Data model and multi-tenancy

> **Status**: implemented and tested locally (unit tests and Testcontainers PostgreSQL). `caj-migrate`, the database roles and the IBAN key
> have not run in Azure yet: the first pipeline run with S3 is also the first run of the migration step ([infra.md](infra.md#5-database-roles-and-migrations)).

**Goal**: the core schema, tenant isolation proven by tests, and migrations applied by the pipeline.

Delivered:

- The schema of [architecture.md](architecture.md#4-data-model-s3): `tenants`, `tenant_members`, `eb_applications`, `bank_connections`, `bank_accounts` with `bank_account_holders`, `balances`, `transactions` (`jsonb` raw with masked IBANs), `categories`, `classification_rules`, `mcc_map`, `sync_runs`, `audit_log`; the initial EF Core migration. Adjusted for what the spike showed.
- Tenancy in layers ([0002](decisions/0002-tenancy-model.md)): `tenant_id` everywhere, composite foreign keys, query filters that throw without a scope, a `SaveChanges` guard, an explicit system scope.
- `Money`, `Currency`, `MaskedIban`, `IbanHash`; IBAN HMAC key from Key Vault, required at start-up ([0003](decisions/0003-iban-hashing.md)).
- Deduplication ([0001](decisions/0001-transaction-deduplication.md)), including two identical transactions on the same day; per-person shares so family and person totals add up.
- Seeds: the Spanish category template (18 + 61, with Impuestos) copied per tenant by `CreateTenant`, and `mcc_map`.
- Migrations in the pipeline ([0004](decisions/0004-migrations-and-database-roles.md)): `caj-migrate` with the application image, owner and application database roles.

Not in S3: authentication and any endpoint (S4), the Enable Banking client (S5), connecting banks (S6), sync and the use of the dedup scheme (S7), classification and the rules engine (S8), the dashboard (S10).

Done when: the pipeline applies the migrations in Azure, the app is still healthy and the tests are green. The last two are verified on the first run.

## S4 · Authentication, family tenant and invitations

> **Decision change (2026-12-12)**: no local passwords or passkeys. Sign-in is only through Google and Microsoft with OpenID Connect, in a BFF
> (the browser never receives a token). Design and reasons: [0005](decisions/0005-external-identity-providers.md).

**Goal**: the two of you sign in, each with your own Google or Microsoft account, to the same family tenant.

- ASP.NET Core as confidential OIDC client (code + PKCE, `state`/`nonce`, `SaveTokens = false`). Microsoft multi-tenant + personal accounts with a
  `tid`-aware issuer validator, identified by `tid:oid`; Google by `sub`. **Never by e-mail**: no account is created, matched or linked by it.
- Cookie `__Host-mottainai` (`Secure`, `HttpOnly`, `SameSite=Lax`), sessions in PostgreSQL (revocable: logout, all devices, member removal), sliding 7 days
  and absolute 30. Data Protection keys in PostgreSQL wrapped with a Key Vault key. Forwarded headers and a configured public origin for `redirect_uri`.
- No public sign-up. A **platform administrator**, nominated by e-mail in Key Vault configuration and promoted at the first verified sign-in, creates
  families at `/admin`. Members join with a single-use, hashed, 72-hour invitation (`/invite#<token>`).
- Roles `Owner` and `Member` through authorization policies; the tenant scope of S3 is opened per request from the session.
- CSRF (antiforgery header + custom header + Origin/`Sec-Fetch-Site`), 401/403 JSON on `/api` and `/auth`, rate limiting including the callbacks, audit log.
- Frontend: login page, app shell, invitation acceptance, platform admin, members (Owner), account (providers, link/unlink, sign out everywhere).
- Tests: unit, integration (Testcontainers) and Playwright against a mock OIDC provider.

Not in S4: banking (S5+), CSP (S11). MFA cannot be enforced on consumer accounts: the account page recommends it at the provider.

Done when: in production the platform admin signs in with Google or Microsoft, creates the family, invites a second person who accepts with their own
provider, both see the same (still empty) app, an uninvited account is rejected, and no token reaches the browser.

## S5 · Enable Banking client

> **Status**: implemented and tested locally (unit tests, WireMock contract tests over the Mock ASPSP capture and synthetic fixtures, a log guard). **Not yet proven in Azure**: that needs
> `infra/bootstrap/bootstrap.sh` re-run by a person (a new role is allowed), a deployment, and one call to the temporary diagnostic ([enable-banking-client.md](enable-banking-client.md#proving-it-in-azure-temporary)).
> The sandbox smoke test and the real-Key-Vault test exist but are skipped unless their variables are set.

**Goal**: a robust client and the key service behind it, independent of the UI, for S6 and S7.

Delivered ([enable-banking-client.md](enable-banking-client.md), [0006](decisions/0006-jwt-signing-in-key-vault.md)):

- `IBankDataProvider` and provider-neutral DTOs (the raw JSON of each item kept byte for byte, never stored unsanitised), the domain exceptions with the error mapping, `TransactionPaging`.
- The typed client: JWT per connector signed in Key Vault (non-exportable key) or from a local PEM, PSU headers passed explicitly, retries only for GETs, `Retry-After` honoured briefly, no circuit breaker, one log line per call and nothing financial in logs or traces.
- Pure mappers to the internal model with the IBAN masked and hashed, and an adapter seam per bank with the Mock ASPSP adapter. No real-bank adapter: no real bank has been captured yet.
- `IConnectorKeyService` (create a non-exportable key and return the public certificate, import a PEM, delete) and the `Key Vault Certificates Officer` role for the app.
- The S1b spike now runs on the new client, with the same URLs and behaviour (Development only), so the deferred real-bank run is unaffected.
- A temporary platform-administrator diagnostic that creates a key, signs a JWT, verifies it and deletes the key, to prove the Azure path; to be removed after it passes.

Not in S5: connector management and the bank connection flow (S6), the sync engine (S7).

Done when: the contract, mapping and signer tests pass against the fixtures; the sandbox smoke test passes when enabled; in Azure the app creates a connector key and signs with it (the diagnostic).

## S6 · Connectors and bank connection

**Goal**: both family members can connect their real banks in production and check the first import against their banking apps.

Delivered in the repository: connector management (Key Vault key or imported PEM, public certificate download, Control Panel instructions, Application ID validation, delete with revocation and keep/delete data);
connecting a bank with a single-use `state` bound to user, tenant, connector and bank; the real `/banking/callback` (302 to the SPA, a fragment hand-off when there is no session); reconnect, revoke, joint-account
detection; the **first import of the whole history** through a database-backed queue inside `ca-web` ([0007](decisions/0007-import-execution-model.md)); "Sync now" (incremental, from the last booked date minus 7 days, with
PSU headers); and minimal views (accounts with balance, transactions with filters and search, monthly summary per account). The S1b spike web code is gone. The family guide and the real-world acceptance
checklist are in [guia-conectores.md](guia-conectores.md).

**Done (✅) when**: a person has connected a real bank in production and the checklist passes. Needs first: S3's first `caj-migrate` run in Azure, S4's provider registrations and secrets, the S5 proof in Azure
(`bootstrap.sh` re-run for Certificates Officer, then the diagnostic; the diagnostic endpoint stays until it has passed).

Not in S6: scheduled sync, pending-to-booked reconciliation and the rate-limit scheduling (S7), classification and the rules engine (S8), the dashboard (S10).

## S7 · Robust synchronisation

> **Status**: in progress. Decisions (2026-12-12): the schedule runs **inside `ca-web`** (no `caj-sync`, no Quartz), reusing the S6 queue; the post-sync classification hook applies the movement type only.
> The reasoning is in [0008](decisions/0008-pending-booked-reconciliation.md), [0009](decisions/0009-sync-concurrency-control.md) and [0010](decisions/0010-pending-in-totals.md).

**Goal**: every active connection of every tenant stays up to date twice a day without intervention, with no duplicates, pending movements correctly reconciled, and clear statuses
when something needs attention.

- A scheduler in `ca-web` (06:30 and 18:30, Europe/Madrid, exact across daylight-saving changes) enqueues one `Scheduled` run per usable connection into `sync_runs`; the S6 worker runs it.
- One run per connection at a time (a unique index), whatever started it; the unattended bank budget (4 per rolling 24 h by default) and per-connection exponential backoff.
- Incremental fetch with a 7-day overlap; pending movements reconciled to booked ones and kept for audit, pending that never books is cancelled, a booked movement that vanishes is flagged and never deleted.
- Connection statuses (Active, Expiring, Expiring soon, Expired, Revoked, Rate-limited, Error), an attention banner in the app, a balance snapshot when a balance changes, run metrics.
- A post-sync hook (`IPostSyncPipeline`) that S8 extends with the rules engine (`ClassificationStep`); metrics and the log events S11 will alert on.

Done when: in production the scheduler has run at least two windows, every connection shows the right status, a second consecutive run changes nothing, and one real pending-to-booked
transition has been reconciled correctly. How it works and how to check it: [sync.md](sync.md).

## S8 · Classification: hierarchical categories and tags, rules, reclassification

> **Status**: implemented and tested locally; not yet run in production. How it works, the rule language, the precedence, the change-set lifecycle, the query semantics and the 50,000-movement
> measurement: [classification.md](classification.md). Decisions: [0011](decisions/0011-ltree-hierarchies.md), [0012](decisions/0012-classification-precedence.md), [0013](decisions/0013-change-sets.md).
> Needs `caj-dbinit` to create the `ltree` extension before `caj-migrate` ([infra.md](infra.md#5-database-roles-and-migrations)). The check that closes it: run the Housekeeping scenario on the real
> history and read the uncategorised share (count and amount) from the root summary.

**Goal**: classify any transaction as you wish, with hierarchies and rolled-up totals, reusable from the UI and from the MCP (S9).

- **Categories**: an N-level tree per tenant (`ltree`); each transaction has **one** category, so totals never double count (*Housekeeping › Salary*, *Housekeeping › Taxes*).
- **Tags**: also a tree, and a transaction can have **several**; cross-cutting views (for example *Taxes › Social security*) whose totals can overlap, and the UI says so.
- **Rollup**: a node's total is the sum of its subtree, with the breakdown by children. Tree operations: create, rename, move, merge, archive, keeping history.
- **Rules engine** (moved up from M2): conditions on description (contains or regex), counterparty, counterparty IBAN hash, amount, account, holder, MCC, bank code, day of month; actions set
  the movement type, category, tags and merchant alias. Priority and order; **dry-run preview**; apply to the whole history or only to new rows. A manual correction beats rules and can become one.
- **Change sets**: every bulk change (a rule applied, a batch reclassification) is recorded with author and origin (UI, MCP, system) and can be **undone**.
- Starting classification: internal transfers by own-IBAN hash, card settlements, seed rules (supermarkets, utilities, telecoms, insurers, tax office, council, traffic authority,
  social security, payroll) and the MCC map where present. The S7 hook plugs the engine in.
- All logic lives in application handlers with their own authorisation and audit; the UI and the MCP are adapters.

Done when: you can create *Housekeeping › Salary / Taxes*, create the two rules, preview them, apply them to the whole history, see *Housekeeping*'s total with its breakdown, and undo it.

## S9 · MCP server for Claude

**Goal**: from Claude, explore and update the data: search, reclassify, create categories, tags and rules, and analyse totals and evolution. Design and open questions: [mcp.md](mcp.md).

- A remote MCP endpoint (Streamable HTTP) in the app with the official C# SDK; an own OAuth 2.1 authorisation server (OpenIddict) in front of the S4 sign-in; audience-bound short-lived tokens; scopes `finance.read` and `finance.write`.
- Read and write tools over the S8 handlers; writes in two steps (preview, then confirm), size limits, everything audited with origin "MCP" and undoable.
- Prompt-injection defence: bank descriptions are returned as untrusted data and no write happens without an explicit confirmation.

Done when: you add the connector in Claude, sign in with Google or Microsoft, and from a conversation find the household-employee payments and the social-security contributions, create
the hierarchy and the rules, apply them, and see the yearly evolution of *Housekeeping* split into Salary and Taxes.

## S10 · Dashboard and PWA

**Goal**: the first visible value in the app.

- Month KPIs (income, expenses, net saving, saving rate, without internal transfers); last 12 months income versus expenses; spending by category with drill-down through the tree down to the transactions.
- Basic evolution of a node (category or tag) with the breakdown by children (the full version, with CAGR and inflation, stays in M3). Totals count booked movements only ([0010](decisions/0010-pending-in-totals.md)).
- Balances per account and connection status; a transaction explorer filtered by tree node.
- PWA: manifest, icons, install; the service worker still caches only the shell.

Done when: both of you can install the app on a phone and see the month and the evolution of any category with its breakdown.

> **Status**: implemented and tested locally (integration tests of every metric rule, component tests, Playwright with axe at 375 px and at desktop width). Definitions, views, endpoints and the PWA: [dashboard.md](dashboard.md). Not yet proven in production.

## S11 · Hardening, observability and go-live

**Goal**: close M1 with something that can be trusted.

- Security review: CSP, HSTS, headers, rate limiting, no financial data in telemetry, least privilege, dependency and image scanning, and the **MCP-specific review** (scopes, audience, revocation, limits, injection attempts).
- Alerts on what S7 already emits: a failed sync window, a connection expired or expiring, consecutive failures, 5xx errors.
- Playwright E2E (sign-in against the mock OIDC provider, dashboard, explorer) and MCP integration tests.
- A documented **backup restore test** and runbooks (rotate a connector key, reconnect a bank, add a member, revoke Claude's access, restore).
- Reconciliation of one real month against the bank statements.

Done when: 7 days of sync without intervention, totals match the statements and the MCP has been reviewed.
