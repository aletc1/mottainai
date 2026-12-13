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
| ORM | EF Core + Npgsql, one `MottainaiDbContext` over ASP.NET Identity | Migrations, global tenant filters, `jsonb`. Migrations run in a job, not at start-up ([0004](decisions/0004-migrations-and-database-roles.md)) |
| Background work | **Hosted services inside Web**: the import worker (S6, [0007](decisions/0007-import-execution-model.md)) and the twice-a-day sync scheduler (S7), which only enqueue and run `sync_runs` rows. No `caj-sync` job and no Quartz (decided 2026-12-12: two fixed times do not need it, and an in-process scheduler can follow Madrid time across DST) | One deployable instead of Web + a separate Job. Consequence: the Azure Container App must keep `minReplicas >= 1` so the scheduler fires |
| Azure hosting | Container Apps (workload profiles) in a VNet, private PostgreSQL, Key Vault, deployed from `infra/` (Bicep) with `azd` and GitHub Actions (OIDC) | See [infra.md](infra.md) |
| Secrets | Azure Key Vault + Managed Identity | One Enable Banking key per connector, preferably non-exportable |
| Observability | OpenTelemetry (ServiceDefaults) → Application Insights in Azure | |
| Classification (S8) and MCP (S9) | Hierarchical categories and tags (N levels, `ltree`), a rules engine and undoable change sets ([classification.md](classification.md)); a remote MCP server at `/mcp` with the official C# SDK and an OpenIddict authorisation server used only for MCP clients (S9, [mcp.md](mcp.md)) | Lets Claude explore and reclassify the family's data through the same application services as the UI |
| Authentication | **Google and Microsoft through OpenID Connect, BFF** (S4): ASP.NET Core is the confidential client, server-side sessions, one `__Host-` cookie, no token in the browser. ASP.NET Core Identity only stores users and external logins; no passwords | We run no credentials of our own ([0005](decisions/0005-external-identity-providers.md)) |

## 2. Backend layout (`src/Mottainai.Web`)

```
Domain/           entities and value objects; depends on nothing
Application/      use cases: Commands/{Area}/X.cs (request) + X.Handler.cs (handler); abstractions
Infrastructure/   implementations of Application abstractions: EF Core, Enable Banking client, Key Vault
Controllers/      thin HTTP adapters; only call IMediator.Send
Views/            pure renderers (e.g. the banking callback page)
Hosting/          pipeline helpers (static files, SPA fallback)
```

Market data (INV-1) lives in the same layers under `Market` folders and is **global**, not tenant, data: tables without `tenant_id` ([ADR 0017](decisions/0017-market-data-global-reference.md)), sources behind
interfaces in `Application/Market`, a scheduler and worker in `Infrastructure/Market/Refresh`, and `/api/market` for any member and `/api/admin/market` for the platform administrator. See [market-data.md](market-data.md).

The family's saved investment analyses (INV-2) are **tenant** data that points at that global data: `Domain/Investment` (the analysis schema, pure), `Application/Investment` (freshness) and `Application/Commands/Investment`
(save, get, delete), with the MCP adapters in `Mcp/Tools/MarketTools.cs`, `Mcp/Tools/AnalysisWriteTools.cs` and the prompt in `Mcp/Prompts`. See [mcp.md](mcp.md) and [ADR 0018](decisions/0018-mcp-direct-save-of-analyses.md).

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
                    ├─ /auth/*      sign-in: login, OIDC callbacks (/auth/callback/{google|microsoft}), logout, me, csrf, invitation
                    └─ /banking/callback   redirect target of Enable Banking: answers a 302 to the SPA (S6)
```

- Unknown `/api/*`, `/auth/*` and `/banking/*` paths return 404 and are never answered by the SPA fallback.
- In development the Vite dev server (port 5273) proxies `/api`, `/auth` and `/banking` to the Web project.

## 4. Data model (S3)

Decisions behind it: [0001 deduplication](decisions/0001-transaction-deduplication.md), [0002 tenancy](decisions/0002-tenancy-model.md),
[0003 IBAN hashing](decisions/0003-iban-hashing.md), [0004 migrations and database roles](decisions/0004-migrations-and-database-roles.md).

### Rules

- **Every business table has a `NOT NULL tenant_id`** and every reference between them is a composite foreign key `(tenant_id, x_id) → parent(tenant_id, id)`,
  so PostgreSQL rejects a cross-tenant reference. EF Core adds a global query filter and a `SaveChanges` guard; with no tenant scope a query throws.
  Only `mcc_map` (shared reference data) and the ASP.NET Identity tables are global. Integration tests prove there is no cross-tenant leakage.
- Money is `decimal` in C# and `numeric(18,2)` in PostgreSQL with a `char(3)` currency next to it (`Money`), never floating point. Amounts are **signed**.
- IBANs are stored masked (`ES12 **** **** **** 1234`) plus an HMAC-SHA256 hash for matching; a full IBAN is never persisted.
- The raw bank payload is kept as `jsonb` on each transaction, with every IBAN masked, so history can be re-classified.
- snake_case names, UUIDv7 ids (`Guid.CreateVersion7()`), `timestamptz` in UTC, `DateOnly` for booking and value dates. Enums are stored as text.
- Accounts belong to people through `bank_account_holders` with a `share` (they sum to 1 per account), so a family view (`SUM(amount)`) and a per-person
  view (`SUM(amount * share)`) add up and a joint account is never counted twice.

### Schema

```mermaid
erDiagram
    tenants ||--o{ tenant_members : has
    AspNetUsers ||--o| tenant_members : "user_id (unique: one family per user)"
    tenants ||--o{ eb_applications : has
    tenant_members ||--o{ eb_applications : "owner (tenant_id,owner_user_id)"
    eb_applications ||--o{ bank_connections : uses
    tenant_members ||--o{ bank_connections : "owner"
    bank_connections ||--o{ bank_accounts : grants
    bank_accounts ||--o{ bank_account_holders : "held by"
    tenant_members ||--o{ bank_account_holders : "holds (tenant_id,user_id)"
    bank_accounts ||--o{ balances : snapshots
    bank_accounts ||--o{ transactions : holds
    categories |o--o{ transactions : classifies
    categories |o--o{ categories : "parent (N levels, ltree path)"
    tags |o--o{ tags : "parent (N levels, ltree path)"
    transactions ||--o{ transaction_tags : "tags (Manual|Rule|System)"
    tags ||--o{ transaction_tags : labels
    classification_rules ||--o{ classification_rule_versions : "one row per saved version"
    change_sets ||--o{ change_set_items : "before / after"
    transactions |o--o| change_sets : "last change_set_id"
    transactions |o--o| transactions : "transfer_pair"
    bank_connections ||--o{ sync_runs : logs
    tenants ||--o{ bank_connections : isolates
    tenants ||--o{ bank_accounts : isolates
    tenants ||--o{ bank_account_holders : isolates
    tenants ||--o{ balances : isolates
    tenants ||--o{ transactions : isolates
    tenants ||--o{ sync_runs : isolates
    tenants ||--o{ categories : isolates
    tenants ||--o{ classification_rules : isolates
    tenants ||--o{ tags : isolates
    tenants ||--o{ change_sets : isolates
    tenants ||--o{ audit_log : isolates
    tenants ||--o{ invitations : isolates
    AspNetUsers ||--o{ AspNetUserLogins : "google sub | microsoft tid:oid"
    AspNetUsers ||--o{ auth_sessions : "server-side sessions"
    AspNetUsers ||--o| platform_admins : "may administer families"

    tenants { uuid id PK
        text name
        text time_zone "IANA id, default Europe/Madrid"
        timestamptz created_at }
    tenant_members { uuid tenant_id PK
        uuid user_id PK
        text role "Owner|Member"
        timestamptz created_at }
    eb_applications { uuid id PK
        uuid tenant_id FK
        uuid owner_user_id
        text eb_app_id
        text display_name
        text key_vault_key_name "reference only"
        int account_capacity
        text status
        timestamptz created_at }
    bank_connections { uuid id PK
        uuid tenant_id FK
        uuid eb_application_id
        uuid owner_user_id
        text aspsp_name
        char2 aspsp_country
        text eb_session_id
        timestamptz valid_until
        text status "Active|Expiring|Expired|Revoked|Error"
        timestamptz last_sync_at
        text last_error_code "technical code only" }
    bank_accounts { uuid id PK
        uuid tenant_id FK
        uuid bank_connection_id
        text eb_identification_hash "stable key, unique per tenant"
        text eb_account_uid "session-scoped, rewritten on reconnect"
        text iban_masked "nullable"
        bytea iban_hash "nullable"
        text cash_account_type "CACC|CARD|SVGS|..."
        char3 currency
        text name
        text product
        text display_name
        bool is_active
        timestamptz created_at
        timestamptz updated_at }
    bank_account_holders { uuid tenant_id PK
        uuid bank_account_id PK
        uuid user_id PK "family member (identity)"
        numeric5_4 share "0 < share <= 1; shares of an account sum to 1" }
    balances { uuid id PK
        uuid tenant_id FK
        uuid bank_account_id
        text balance_type "ITBD|ITAV|OTHR|... free text"
        numeric18_2 amount
        char3 currency
        date reference_date "nullable"
        timestamptz fetched_at }
    transactions { uuid id PK
        uuid tenant_id FK
        uuid bank_account_id
        text source "EnableBanking|FileImport|Manual"
        text entry_reference "nullable"
        char64 content_hash
        smallint occurrence
        text status "Booked|Pending"
        date booking_date
        date value_date "nullable"
        numeric18_2 amount "signed"
        char3 currency
        text counterparty_name "nullable"
        bytea counterparty_iban_hash "nullable, unverified"
        text description "nullable"
        char4 mcc "nullable hint"
        text bank_tx_code "nullable"
        text bank_tx_sub_code "nullable"
        jsonb raw "IBANs masked"
        text movement_type
        uuid category_id "nullable"
        uuid merchant_id "nullable, no FK until M2"
        text classification_source "Manual|Rule|Mcc|System|AI, nullable"
        uuid rule_id "nullable"
        bool manual_locked
        uuid change_set_id "nullable"
        uuid transfer_pair_id "nullable"
        timestamptz created_at
        timestamptz updated_at }
    categories { uuid id PK
        uuid tenant_id FK
        uuid parent_id "nullable"
        ltree path "ids as hex, GiST"
        text key "nullable, unique per tenant"
        text name
        text kind "Expense|Income|Transfer|Saving|Refund"
        text nature "Fixed|Essential|Discretionary|Variable, nullable"
        text icon
        text color
        int sort_order
        bool is_active }
    tags { uuid id PK
        uuid tenant_id FK
        uuid parent_id "nullable"
        ltree path
        text name
        text color
        bool is_active }
    transaction_tags { uuid tenant_id PK
        uuid transaction_id PK
        uuid tag_id PK
        text source "Manual|Rule|System"
        uuid rule_id "nullable" }
    change_sets { uuid id PK
        uuid tenant_id FK
        text status "Draft|Applied|Undone|Expired"
        text origin "Ui|Mcp|System"
        text kind
        jsonb summary
        timestamptz expires_at }
    change_set_items { uuid tenant_id PK
        uuid change_set_id PK
        uuid transaction_id PK
        jsonb before
        jsonb after
        text outcome }
    classification_rule_versions { uuid tenant_id PK
        uuid rule_id PK
        int version PK
        jsonb conditions
        jsonb actions }
    classification_rules { uuid id PK
        uuid tenant_id FK
        text name
        int version
        text seed_key "nullable"
        int priority
        jsonb conditions
        jsonb actions
        bool is_system
        bool is_active }
    mcc_map { smallint mcc_from PK
        smallint mcc_to PK
        text category_key "global, not tenant-scoped" }
    sync_runs { uuid id PK
        uuid tenant_id FK
        uuid bank_connection_id
        text trigger "Callback|Scheduled|Manual"
        timestamptz started_at
        timestamptz finished_at
        text status
        int tx_new
        int tx_updated
        text error_code }
    audit_log { uuid id PK
        uuid tenant_id FK
        uuid user_id "nullable = system"
        text action
        text target_type
        text target_id
        timestamptz at
        jsonb details }
    invitations { uuid id PK
        uuid tenant_id FK
        bytea token_hash "SHA-256 of 32 random bytes, unique; the token is never stored"
        text role "Owner|Member"
        text email_hint "nullable, display only"
        uuid created_by_user_id "nullable = platform admin / system"
        timestamptz created_at
        timestamptz expires_at "72 h"
        timestamptz accepted_at "nullable, single use (xmin concurrency)"
        uuid accepted_by_user_id "nullable"
        timestamptz revoked_at "nullable" }
    auth_sessions { text id PK "256-bit random, the cookie references it"
        uuid user_id FK
        bytea ticket "Data Protection encrypted: user id and tenant id only"
        timestamptz created_at
        timestamptz expires_at "sliding 7 days"
        timestamptz absolute_expires_at "30 days" }
    platform_admins { uuid user_id PK
        timestamptz granted_at }
```

Indexes: on `transactions` `(tenant_id, booking_date)`, `(tenant_id, category_id, booking_date)` and `(tenant_id, bank_account_id, booking_date)` (dashboard and
multi-year evolution); unique partial `(bank_account_id, entry_reference) WHERE entry_reference IS NOT NULL` and
`(bank_account_id, content_hash, occurrence) WHERE entry_reference IS NULL AND status = 'Booked'` (deduplication). Unique `(tenant_id, key)` on categories,
`(tenant_id, eb_identification_hash)` and, when present, `(tenant_id, iban_hash)` on `bank_accounts` (one row per real account, whoever connected it). The
`(tenant_id, merchant_id, booking_date)` index waits for M2, when merchants exist.

### Authentication tables (S4)

[0005](decisions/0005-external-identity-providers.md). Users are ASP.NET Identity rows with **no password** (a check constraint enforces `password_hash IS NULL`);
their external logins (`AspNetUserLogins`: `google` + `sub`, `microsoft` + `tid:oid`) are the only way in, and no account is ever created, matched or linked by
e-mail. `auth_sessions` (global: looked up before a tenant is known) holds the server-side sessions; deleting rows is the revocation (logout, logout of all
devices, member removal). `platform_admins` (global) names who may create families at `/admin`; `invitations` is tenant-scoped like every business table.
`data_protection_keys` (ASP.NET Data Protection, wrapped with a Key Vault key in Azure) is global and append-only for the application. All four are on the
allowlist of the tenant-isolation test because they are reached before a tenant exists, through the explicit system scope in `IPreTenantLookups` and
`IPlatformAdminQueries`, each on its own short-lived `DbContext`.

### MCP authorisation tables (S9)

[0014](decisions/0014-mcp-audience-isolation.md), [0015](decisions/0015-mcp-tenant-binding-at-consent.md). OpenIddict's store lives in the same database, renamed `oauth_applications`
(clients: dynamic or from a metadata document), `oauth_authorizations` (one row per connection: this is what Connected apps lists and what a revocation ends), `oauth_scopes` (unused) and
`oauth_tokens` (codes and refresh tokens; access tokens are not stored), and `oauth_consent_tickets` (single-use, hashed, 5 minutes). All five are **global**, like `auth_sessions`: a client and a
token are looked up before a tenant is known, and the tenant is a claim bound at consent. They are on the allowlist of the tenant-isolation test. The migration only added tables, so the previous
revision keeps serving.

### Connectors, bank connections and the import (S6)

[0007](decisions/0007-import-execution-model.md). Additive migration `S6ConnectorsAndImport`, which works with S5 still serving.

- `eb_applications` (the connector): `eb_app_id` is nullable until the person pastes it (unique where not null), plus `public_certificate_pem`, `validated_at`, `deleted_at`; the status gains `PendingKey`,
  `PendingValidation`, `Deleted`.
- `bank_connections`: `psu_type`, `created_at`. `Expiring` (≤ 14 days) is computed at read time, not stored.
- **`bank_authorisations`**: the one-time `state` (hash only), user, connector, bank, optional connection (reconnect), `expires_at` (+15 min), `consumed_at`, `outcome_code`; `xmin` guards single use.
- **`bank_connection_accounts`**: every account each connection grants, with its session-scoped uid. `bank_accounts` stays one row per real account (unique identification hash and IBAN hash);
  `bank_accounts.bank_connection_id` is the connection that **imports** it. A joint account reached by a second connection gets a link row only and is not imported twice.
- `bank_accounts.kind` (`Current|Card|Savings|Other`, defaulted from `cash_account_type`, edited by the family, never overwritten by a sync).
- `sync_runs` is the import queue: `Queued`, `requested_by_user_id`, `lease_until`, `attempt`, `tx_skipped`, `xmin`. **`sync_run_accounts`** records, per account, status, new/updated/skipped, oldest and newest
  booking date, the history depth reached (`longest`, `10y`…`90d`, `incremental`) and a failure code.
- All three new tables are tenant-scoped with composite foreign keys, and have a row in `TenantTestData`.

### Synchronisation (S7)

[sync.md](sync.md), [0008](decisions/0008-pending-booked-reconciliation.md), [0009](decisions/0009-sync-concurrency-control.md), [0010](decisions/0010-pending-in-totals.md). Migration `S7Sync`, additive.
This replaces the "ACA Job `caj-sync`" of the Ideation design: the scheduler is a hosted service in `ca-web` that only enqueues `sync_runs`.

- `transactions`: statuses `Superseded` and `Cancelled` appended to the text enum; `superseded_by_id` (composite foreign key to `transactions`) and `missing_from_source_at`. Pending rows are no longer deleted.
- `bank_connections`: `consecutive_failures`, `next_attempt_at` (the backoff). `last_sync_at` is the last **successful** sync and `last_error_code` a technical code. Expiring, Expiring soon, Rate-limited and
  Error-after-failures are computed (`StatusAt`), not stored.
- `sync_runs`: `scheduled_for`, `window_id`, `duration_ms`, `unattended`, `tx_reconciled`, `tx_cancelled`, `tx_missing`; trigger `Retry` appended. Two filtered unique indexes:
  `ux_sync_runs_running (bank_connection_id) WHERE status = 'Running'` and `ux_sync_runs_window (bank_connection_id, scheduled_for) WHERE scheduled_for IS NOT NULL`. `sync_run_accounts` gains the three counters.
- **`sync_windows`** (global, no `tenant_id`, on the allowlist of the tenant-isolation test): one row per scheduled window, unique `window_at`, with counts only (connections, succeeded, failed,
  skipped by reason, transaction counters, budget used). It is written in the explicit system scope.

### Seeds

- **Categories** (`Domain/Categories/categories.es.json`, embedded): 18 top-level and 61 sub-categories, each with a stable `key`, a `kind` and, for
  expenses, a `nature`: Vivienda, Suministros, Alimentación, Transporte, Seguros, Salud, Educación, Ocio, Restaurantes, Compras, Suscripciones, Comisiones
  bancarias, **Impuestos** (IBI, IVTM, tasas municipales, IRPF / AEAT, otros), Ingresos, and the non-expense Transferencias internas, Ahorro e inversión
  and Reembolsos, plus Sin categorizar. `CreateTenant` copies them into each new tenant, so every family can edit its own.
- **`mcc_map`** (`Infrastructure/Persistence/Seeds/mcc.es.json`, embedded): ISO 18245 merchant category code ranges to category keys (the narrowest range
  wins). The code list is the public Visa/Mastercard MCC directory; the mapping to our keys is ours. Applied by the `migrate` step so the table matches
  the file exactly; running it twice changes nothing.

### What the spike changed in the schema

The spike data is sandbox-only (synthetic Danske data in DKK), so these changes widen what is accepted instead of assuming what real banks return.

| Change against the Ideation design | Why |
|---|---|
| `bank_accounts` is keyed by `eb_identification_hash` (unique per tenant); `eb_account_uid` is kept but session-scoped and rewritten on reconnect | The account `uid` is valid only while the session is authorised; the hash is the only stable handle. Whether the hash is the same through two connectors is **unverified** (spike question 6) |
| `iban_masked` and `iban_hash` nullable | `CARD` accounts may have no IBAN, and the sandbox identifies accounts by BBAN and hash |
| No `external_id`, and no columns for `transaction_id`, `transaction_date` or `balance_after_transaction` | Absent from every sandbox transaction; they stay in `raw` if a bank sends them |
| `bank_tx_code` split into `bank_tx_code` and `bank_tx_sub_code`, free text | The sandbox sends a code/sub_code pair of descriptive labels, not numeric codes |
| `mcc` nullable, documented as a hint | Present on 43.5 % of transactions |
| `counterparty_iban_hash` nullable, marked unverified | Counterparty IBANs were absent in the sandbox, but internal-transfer detection (B2) needs it |
| `currency` on every money value, no EUR default | The sandbox is DKK. Multi-currency dashboards are an M3 concern |
| Amount stored signed; no `credit_debit_indicator` column | The API amount is always positive and the sign comes from `CRDT`/`DBIT`; the S5 mapper applies it |
| `booking_date` is NOT NULL, mapped booking → value → transaction date | Deduplication, the indexes and the dashboard need a date; the S5 mapper documents the fallback |
| `balances.balance_type` is free text, `reference_date` nullable | The sandbox returns `ITBD`, `OTHR` and `ITAV`, and a bank may omit the date |
| `raw` stored with IBANs masked; `counterparty_iban_hash` filled at ingest | "Never store a full IBAN" and "keep the raw payload" conflict ([0003](decisions/0003-iban-hashing.md)) |
| `last_error` is now `last_error_code` | Bank error text may carry financial data (invariant 7) |
| `categories.key` and `kind` added | The MCC map and rules refer to keys that survive renaming; `kind` marks transfer, saving and refund categories |
| `holder_user_id` and `is_joint` replaced by `bank_account_holders` with a `share`; an extra unique `(tenant_id, iban_hash)` | Per-person and per-family views with no double counting; the same account connected by two family members stays one account |

### Changes to apply in the Ideation docs (outside this repo)

- S5 (`08-arquitectura.md` §5–7, `10-sesiones-milestone-1.md`): the client and its rules are in [enable-banking-client.md](enable-banking-client.md); signing is in Key Vault with non-exportable *certificate* keys and the app needs `Certificates Officer` ([0006](decisions/0006-jwt-signing-in-key-vault.md)); S5 is done in the repository and its Azure proof is pending; S6 is next.
- `08-arquitectura.md` §4: replace the data model with the schema above (it supersedes the old sketch), §6 idempotency with
  [0001](decisions/0001-transaction-deduplication.md), §7 database row with [0004](decisions/0004-migrations-and-database-roles.md), and add the IBAN rule of [0003](decisions/0003-iban-hashing.md).
- `10-sesiones-milestone-1.md`: S3 is done (`caj-migrate` runs the migrations in the pipeline); its "done" line adds the role split and the manual Key Vault step.
- `08-arquitectura.md` §1, §2, §6 and `10-sesiones-milestone-1.md` S2 and S7: sync is **not** an ACA Job (`caj-sync`); the repository decided on 2026-12-12 to schedule it inside `ca-web` (Europe/Madrid, DST-exact) and run it through the S6 queue. §6's upsert key also lacks `occurrence` ([0001](decisions/0001-transaction-deduplication.md)).
- `10-sesiones-milestone-1.md`: the S1b to S6 ticks are ahead of the repository, which only marks what has run (see the status notes in [milestone-1-sessions.md](milestone-1-sessions.md)).
- `11-mcp.md`: the tenant claim `tid` collides with Microsoft's `tid` in the `tid:oid` identity key (use another name); "importes en EUR" must be "each row's own currency"; CIMD plus DCR (§3) contradicts S9's pre-registered client in `10-sesiones-milestone-1.md`. Taken to [mcp.md](mcp.md) as an open question.
- `03-funcionalidades.md` B2: internal transfers are matched against the hash of **any** account of the tenant, and `bank_account_holders` splits shared accounts.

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
| Database rights | The application has data rights only (`mottainai_app`): no DDL, no migration history, read-only reference data, append-only audit log. Tables belong to `mottainai_owner`, which only the migration step uses ([0004](decisions/0004-migrations-and-database-roles.md)) |
| Sessions | Sign-in only through Google and Microsoft (OIDC code + PKCE, BFF). The browser never receives an access, ID or refresh token: only the encrypted `__Host-mottainai` cookie (Secure, HttpOnly, SameSite=Lax, path `/`) referencing a server-side session (7 days idle, 30 days absolute, revocable). Tokens are validated and discarded (`SaveTokens=false`) ([0005](decisions/0005-external-identity-providers.md)) |
| CSRF | For every unsafe request under `/api` and `/auth`: same-origin check (`Sec-Fetch-Site` / `Origin`), the custom header `X-Mottainai-Request`, and an antiforgery token (`X-XSRF-TOKEN`, from `GET /auth/csrf`). `GET` has no side effects; `/api` and `/auth` answer `401`/`403` JSON, never a redirect |
| Access | No public sign-up. An unknown identity is rejected and leaves no user row. Members join by invitation (random 32-byte token, stored hashed, single use, 72 h, revocable, link `/invite#<token>` so the token never reaches a server log). Roles Owner/Member by authorization policy; removing a member revokes their sessions at once |
| Sign-in callbacks | `/auth/callback/*` carries the one-time `code` and `state` like the bank redirect: request logs are off and the trace `url.query` is redacted for it too; rate limited |
| Tenant isolation | `tenant_id` everywhere, composite foreign keys, query filters that throw without a scope, a `SaveChanges` guard, an explicit system scope ([0002](decisions/0002-tenancy-model.md)) |
| IBAN | Masked form plus HMAC-SHA256 with a key from Key Vault; raw payloads and free text are masked too ([0003](decisions/0003-iban-hashing.md)) |
| Security headers | Every response carries `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy`, `Cross-Origin-Resource-Policy: same-origin` and `frame-ancestors 'none'`, and `Cross-Origin-Opener-Policy: same-origin` except on `/login`, `/consent`, `/auth/*` and `/oauth/*` (a client's window must keep its opener); HTML also gets a CSP (`default-src 'self'`, `script-src 'self'`, `style-src 'self'` (no inline style: React and Recharts use the CSSOM; no `<style>` element, no nonce because the service worker precaches `index.html`), `img-src 'self' data: https:` (the bank logos come from the provider's host), `connect-src 'self'`, `form-action 'self'`, `base-uri 'none'`, `object-src 'none'`). The SPA must keep working under it: no inline script, no external font or script |
| MCP | `/mcp` accepts only an audience-bound bearer token, `/api` and `/auth` only the cookie ([0014](decisions/0014-mcp-audience-isolation.md)); the family is bound at consent ([0015](decisions/0015-mcp-tenant-binding-at-consent.md)); writes are drafts ([0016](decisions/0016-mcp-two-step-writes.md)); revocation is checked on every call; limits, audit and untrusted-text handling in [mcp.md](mcp.md). The query strings of `/oauth/*` and of the consent API are kept out of request logs and the trace `url.query` is redacted |
| Transport | Azure ingress redirects HTTP to HTTPS; the app adds HSTS (2 years, `includeSubDomains`, no `preload`: the apex belongs to the organisation) behind it (forwarded headers) outside Development |

## 6. Current state (S1b: sandbox done, real banks deferred; S2: deployed; S3: data model in the repository; S4: authentication in the repository; S5: Enable Banking client in the repository; S6: connectors, bank connection and import in the repository; S7: scheduled sync in the repository; S8: classification in the repository; S9: MCP server in the repository)

What exists:

- Solution with `Mottainai.AppHost`, `Mottainai.ServiceDefaults`, `Mottainai.Web`, and the unit and integration test projects.
- `GET /api/health`: runs the registered health checks (including PostgreSQL) and returns JSON; 503 when unhealthy.
- `GET /banking/callback`: the real redirect target (S6, see below); `/dev/*` no longer exists.
- `Infrastructure/EnableBanking`: the S5 client (see below).
- `tools/Mottainai.SpikeTools`: aggregated analysis of the dumps, fixture anonymiser and fixture scanner.
- React SPA with a home page that calls `/api/health` and renders it with shadcn components.
- Public `/privacy` and `/terms` pages (English and Spanish) in the SPA: the bank-connection provider asks for their URLs before it registers an application. They describe what the application does, so they change with it.
- A persistent local PostgreSQL container.

- S2: the root `Dockerfile` (one image with the API and the built SPA), `infra/` (Bicep for the whole Azure environment, the bootstrap script, the database-role job), `azure.yaml`, `.github/workflows` (CI on pull requests, deploy on `main` with OIDC), passwordless PostgreSQL (`Aspire.Azure.Npgsql`), the Azure Monitor exporter and HSTS behind the ingress. Deployed once by hand; see [infra.md](infra.md) for what was verified.

- S3: the data model of section 4 (`MottainaiDbContext`, the initial migration, tenant scopes, seeds, `CreateTenant` and `SetAccountHolders`), the `migrate` verb and `caj-migrate`, the `mottainai_owner`/`mottainai_app` database roles, the IBAN HMAC key from Key Vault, and tests that prove the isolation. Its first run in Azure is pending; see [infra.md](infra.md#5-database-roles-and-migrations).

- S4: sign-in with Google and Microsoft (`/auth/*`), server-side sessions, the tenant scope opened per request from the session, invitations and members (`/api/invitations`, `/api/members`), the account page (link and unlink providers), the platform administrator and `/admin`, CSRF and rate limiting, and the SPA pages (login, invitation, members, account, admin, app shell). Tested with unit and integration tests and with Playwright against a mock OIDC provider (`e2e/`). Not yet run in Azure: it needs the provider registrations and secrets of [infra.md](infra.md#12-sign-in-providers-s4).

- S5: the Enable Banking client ([enable-banking-client.md](enable-banking-client.md), [0006](decisions/0006-jwt-signing-in-key-vault.md)): `IBankDataProvider` and its normalised model, JWTs signed in Key Vault with non-exportable keys (or from a local PEM in development), error mapping, GET-only retries, mappers that mask and hash IBANs, `IConnectorKeyService`, a per-bank adapter seam (Mock ASPSP only) and a temporary admin diagnostic to prove the Azure path. Tested with unit tests, WireMock contract tests and a log guard; **not yet run in Azure**: it needs the `Key Vault Certificates Officer` role ([infra.md](infra.md#10-manual-steps-everything-that-is-not-automated), step 8) and one call to the diagnostic.

- S6: connectors (`/api/connectors`), connecting, reconnecting and revoking banks (`/api/bank-connections`, `/api/banks/aspsps`, `/banking/callback`), the importer and its in-process queue worker
  ([0007](decisions/0007-import-execution-model.md)), "Sync now", and the minimal data views (`/api/accounts`, `/api/accounts/{id}/summary`, `/api/transactions`), with the SPA pages `/connectors`,
  `/connectors/new`, `/banks`, `/banks/connect`, `/banks/{id}`, `/banks/finish`, `/accounts`, `/transactions`. Tested with integration tests (WireMock Enable Banking, Testcontainers) and with
  Playwright against a fake Enable Banking. **Not yet run in Azure or against a real bank**: it needs everything S3, S4 and S5 are waiting for, and the real-world checklist of [guia-conectores.md](guia-conectores.md).

- S7: the scheduler (06:30 and 18:30 Europe/Madrid, in `ca-web`), one run per connection at a time, the unattended bank budget and backoff, pending-to-booked reconciliation, the connection statuses, `GET /api/attention` and the banner, the post-sync hook, `Mottainai.Sync` metrics and alert log events ([sync.md](sync.md)). Tested with unit, integration (WireMock, Testcontainers) and Playwright tests. **Not yet proven in production**: it needs two real scheduled windows and one real pending-to-booked reconciliation (evidence queries in [sync.md](sync.md#9-evidence-for-done-when-no-personal-data)).

- S8: category and tag trees (`ltree`, [0011](decisions/0011-ltree-hierarchies.md)), the rules engine and its precedence ([0012](decisions/0012-classification-precedence.md)), change sets ([0013](decisions/0013-change-sets.md)), the post-sync `ClassificationStep`, the search and the totals by node (`/api/categories`, `/api/tags`, `/api/rules`, `/api/change-sets`, `/api/classification`, the extended `/api/transactions`) and the SPA pages `/categories`, `/tags`, `/rules`, `/change-sets`. See [classification.md](classification.md). Tested with unit and integration tests (including the Housekeeping scenario and a 50,000-movement measurement). **Not yet proven in production**: it needs the Housekeeping scenario on the real history and the uncategorised share of the root summary.

- S9: the MCP server (`/mcp`, 21 tools over the S8 services), an OpenIddict authorisation server for MCP clients (`/oauth/*`, `/.well-known/*`, metadata-document clients and dynamic registration), the consent screen (`/consent`, `/api/oauth/consent`), Account → Connected apps (`/api/account/connected-apps`), security headers and the CSP, and the rule that `/api` refuses bearer tokens. See [mcp.md](mcp.md). Tested with unit, integration (including the official C# MCP client) and Playwright tests. **Not yet run in Azure**: it needs the certificates of [infra.md](infra.md#13-mcp-authorisation-certificates-s9) and a real connection from Claude.

What does not exist yet: the dashboard (S10).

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
