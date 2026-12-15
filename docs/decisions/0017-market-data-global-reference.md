# 0017 · Market data is global reference data

**Status:** accepted (INV-1; extended by INV-4, INV-5, INV-6 and INV-7 below). The tables, their rights and the tests are in; the first run of the refresh in Azure is pending.

## Context

The investment path (INV) shows what any family can look at: instruments, prices, histories, dividends, profiles, FX rates. These are public facts about the market, identical for every
family, and expensive to fetch (rate limits, paced sources). Keeping one copy per tenant would multiply the calls by the number of families for no benefit, and a tenant column would
say nothing true about them. Invariant 6 ("`tenant_id` on every business table") was written for family data; `mcc_map` was already its one exception.

## Decision

The market tables are **global**: no `tenant_id`, no `ITenantScoped`, no query filter. They are `market_instruments`, `broker_catalog`, `instrument_symbols`, `market_quotes`,
`market_daily_bars`, `market_dividends`, `market_dividend_stats`, `market_intraday_cache`, `company_profiles`, `asset_descriptions`, `fx_rates`, `index_memberships`, `instrument_risk_metrics`,
`market_refresh_runs`, `market_source_health`, (INV-4) `market_fundamental_years`, `market_fundamental_snapshots` and `instrument_classifications`, (INV-5) `official_companies`, `official_source_state` (with `index_cursor_at`, the ESEF index position), `official_reports` (one row per ESEF report read, with its attempts), `official_filings` and `filing_sections`, and (INV-6) `funnel_runs`, `funnel_evaluations`, `funnel_metrics` and `focus_changes`, and (INV-7) `check_runs`, `instrument_checks`, `instrument_check_changes` and `check_reference_rates`. They live in `Domain/Market`, and the test allowlist admits that namespace and nothing else.

What makes this safe, and what it does not change:

- **No family data in them, ever.** A tenant row never references a market row's content, and a market row never holds a tenant id, a user, a holding or a price a person typed in. If a
  later session needs per-family market data (a portfolio, a price the family entered), that is a new tenant-scoped table that *references* an instrument by id.
- **Unlike `mcc_map`, the application writes them**: its own jobs (the refresh worker and the on-demand loaders) keep them current. So `mottainai_app` has the ordinary
  `SELECT/INSERT/UPDATE/DELETE` on them (the default privileges of `infra/dbinit/roles.sql`; `AppRoleGrants` narrows nothing here) and, like every table, no `TRUNCATE` and no DDL. Schema changes stay with
  the migrate step (ADR 0004). A test proves the rights (`DatabaseRoleTests`): data manipulation works on the market tables, `TRUNCATE` is refused, and a snapshot of the application role's
  rights shows that every table has the default rights except the three deliberately narrowed ones, so nothing else was opened by accident.
- **The tenant guard does not apply, so the code does.** The global filter and the `SaveChanges` guard only look at `ITenantScoped`. Market code opens no tenant scope and no system scope
  (nothing here needs the explicit, logged system scope). The ban on `ExecuteUpdate`, `ExecuteDelete` and raw SQL (`TenantFilterBypassTests`) stays: writes are tracked EF, and a concurrent
  insert is settled by the unique key (`IsUniqueViolation`).
- **Row-Level Security (M2) must exclude these tables**, as it does `mcc_map` and `sync_windows`.
- **Refresh runs are their own lock**, the ADR 0009 pattern: `ux_market_runs_window (kind, scope, window_at)` lets two replicas plan a window once, and `ux_market_runs_running (kind, scope)`
  lets one run of a kind and scope execute at a time. Claims are guarded by the row version.
- **Every stored value keeps its source and the time it was fetched**, and the application shows them. Prices are `numeric(20,8)`, never floating point.
- **Company accounts are never overwritten** (INV-4): `market_fundamental_years` has one row per instrument, fiscal year and **source**; a changed value marks the old row `superseded_at` and inserts a new one, an unchanged one moves `last_confirmed_at`, so the table says what was known when. Where two sources have the same year the official one wins on read. A sector correction by a person (`instrument_classifications`, origin `Manual`) is never replaced by an automatic source.
- **Official accounts are keyed by company** (INV-5, [market-data.md](../market-data.md) section 14): `market_fundamental_years.instrument_id` is **nullable** and a nullable `company_id` references `official_companies`; a check constraint says exactly one of the two is set (Yahoo rows keep the instrument, official rows the company), and each has its own partial unique index on `(…, fiscal_year, source)` for current rows. An instrument reads a company's rows through `market_instruments.official_company_id`. A company with no instrument stays in the table, unranked: **no instrument is ever created from a bulk list**. Official rows add `filed_on`, `accession`, `form`, `date_basis` and `figure_notes`, and are versioned by filing like INV-4's rows. `official_filings` and `filing_sections` hold the latest two annual reports of linked companies, as plain text: third-party text, never executed or rendered, untrusted wherever it is sent. The SEC contact is a secret and never reaches these tables. ESEF (part B) uses the same tables with source `esef` (identifier = LEI) and links stocks only by LEI; the register needs no secret.
- **The funnel's snapshots are append-only** (INV-6, [funnel.md](../funnel.md)): a run of the weekly screen is written once and never changed. `AppRoleGrants` revokes `UPDATE` and `DELETE` on `funnel_runs`, `funnel_evaluations` and `focus_changes`, and `UPDATE` on `funnel_metrics`, whose rows alone may be deleted (the retention window drops the inputs of old runs, never the ranks); `DatabaseRoleTests` proves it. Deletes are tracked entity deletes of rows known by their key, never the banned bulk delete. Like the rest of this ADR, they hold public instruments and their ranks, never what a family did.
- **The warning checks are global too** (INV-7, [checks.md](../checks.md)): they are computed from stored market data, the same for every family, and hold no family data. `AppRoleGrants` revokes `UPDATE` and `DELETE` on `check_runs`, `instrument_check_changes` and `check_reference_rates` (each run, each level change and each risk-free reference setting is kept); `instrument_checks` is the current state and takes the ordinary rights. A platform administrator sets the reference; the action goes to the log, not to `audit_log` (that is per family). They hold levels, reason codes and figures, never a verdict or a text.
- **Raw payloads of the sources are not stored** and are never committed: fixtures in the repository are synthetic (CLAUDE.md).

## Consequences

- One fetch serves every family; the cost of the sources does not grow with the number of tenants.
- Any member of any family can read any market row (the endpoints need a signed-in member, nothing more); a platform administrator can correct classifications and symbols.
- A bug in market code that wrote a wrong row would be visible to every family. The mitigation is the same as for any shared data: the source and time on every figure, and the admin correction.
- Opening the app to other families is a licensing question for the sources (Yahoo Finance is personal use only), not a tenancy one: `Market:AllowPersonalUseSources` is the switch.
