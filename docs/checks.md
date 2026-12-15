# Warning checks, "Comprobaciones" (INV-7)

The seventh session of the investment path. For every stock, **short sentences with ✅ / ⚠️ / ⛔ / ⓘ under five questions**, each with its figure, its threshold, the date and source it rests on and a "why it matters" that a person without financial training can read in seconds. They are
information, not advice: **no overall grade, no "suitable", no "buy", no colour on the company's name**. They are computed by code, the same for everybody, from stored data only (no family data, no model in the app, no source call). Claude reads them over MCP and explains them
([mcp.md](mcp.md)). The tables are global reference data ([ADR 0017](decisions/0017-market-data-global-reference.md)). The "En el foco" page and the explorer filters in the UI are INV-8 ([funnel.md](funnel.md) section 13).

## 1. What was decided

| Decision | Why |
|---|---|
| **A pure engine, `CheckEngine.Evaluate(input, parameters, fx, asOf)`** | No clock, no I/O, no unordered collection: the same input gives the same results (a test shuffles the accounts). The as-of is the run's window (a manual run: its creation; an on-demand recompute: the moment it runs), never read inside |
| **A result is a level, a reason and facts, never a text** | `CheckResult` has the level, a technical reason code, `Figures` (numbers, thresholds included), `Labels` (dates, sources, currencies, bases) and `Notes`. The page writes the sentences from its dictionaries and the MCP answer adds an English "why it matters" |
| **Sentences live in the SPA dictionaries (English and Spanish); the server has English only for MCP** | CLAUDE.md: every user-visible string goes through `web/src/lib/i18n`. `CheckTexts` (Application) holds the question names and the two-sentence "why it matters" for `get_checks` only. Both are tested for words of advice |
| **No data is never green** | A missing figure is `NoData` with its reason ("Sin datos"); a check that does not apply is `NotApplicable`. Neither counts as "fine" |
| **On the page, fine and no-data lines are folded away by default** | The block shows alerts, warnings and information; "fine", "no data" and "does not apply" lines open with one toggle ("Mostrar 6 bien · 2 sin datos · 1 no aplica"), so the checks fit in the page's side column. The counts (fine, no data, does not apply) are always written apart, never merged: the summary sentence leaves "does not apply" out of "no data", and so does the toggle. The summary sentence (counts) stays visible |
| **Banks and insurers get "no aplica" on debt, free cash flow, payout and margin trend** | Their cash-flow statements, debt and margins are not comparable with other companies', which is why the funnel leaves them out too. Price, return, risk, dilution, quality and data checks still run. Only net debt over EBITDA was in the design's table; the others were added for the same reason |
| **Thresholds are `Market:Checks:*`, a record apart from the funnel's** | `CheckParameters` has its own `Canonical()`, hash and version. Adding them to `FunnelParameters` would change the funnel's hash and stamp reason `Params` on every funnel movement |
| **The risk-free reference is a table, not a setting** | A platform administrator sets it in `/admin` with its label and date; every setting is kept and every run stores the one it used |
| **A `Checks` run is queued by the funnel job when it publishes, and nightly at 23:30 Madrid** | The checks read the weekly run's valuations and quality percentiles, and runs of different kinds can execute at the same time on two replicas, so a fixed time after Monday 06:00 would not guarantee the order |
| **Trading hours are a table of their own** | `ExchangeSchedules` makes `MarketWindowPlanner` create an end-of-day window (and Yahoo calls) for every venue it lists. "Before you place an order" must know Tokyo's lunch break without that |

## 2. The five questions and every check

Fractions are fractions (0.09 is 9 %); percentiles run 0 to 100. The defaults are those of `CheckParameters` (section 10). "Latest year" is the latest fiscal year of the accounts after `FunnelAccounts.Normalise` (the same call as the funnel: official before Yahoo, one row per year, the latest year's currency).

### Is it expensive? (`expensive`)

| Key | Formula and inputs | ✅ | ⚠️ | ⛔ |
|---|---|---|---|---|
| `price-vs-range` | Today's price, converted to the accounts' currency at the ECB rate of the price's date, against the **latest weekly run's** valuation range ([funnel.md §4](funnel.md)) | at or below the base value | above the base, at or below the optimistic | above the optimistic |
| `implied-return` | The yearly rate that takes today's price to the base scenario's **undiscounted** value (`ValuationCalculator.ImpliedReturn`, `ValuationYears` of the run) plus the run's dividend yield | at least 9 % | below 9 % but at least the risk-free reference | below the reference |
| `pe-vs-history` | Price over the latest earnings per share, against the average of the company's own price-to-earnings at its fiscal year-ends (`ValuationCalculator.OwnPeHistory`: the close at each year-end over that year's EPS, in the accounts' currency; the latest 10 years that have both) | at or below its average | up to 30 % above it | more than 30 % above |

Without a reference (none set), `implied-return` compares only with 9 %: below it is ⚠️ with the note `reference-not-set`. With one, the line shows its rate, label and date.

### Is it a good business? (`business`)

| Key | Formula and inputs | ✅ | ⚠️ | ⛔ |
|---|---|---|---|---|
| `fcf-years` | Free cash flow (`FunnelAccounts.Fcf`) of the last 5 years (`FunnelAccounts.FcfWindow`): positive years over known years | all, or all but one | more than half but two or more fail | half or fewer positive |
| `margin-trend` | Operating income over revenue for the last 5 years that have both; falls in a row at the end, a change smaller than 0.5 points counting as stable | fewer than 2 falls in a row | 2 falls in a row | 3 or more |
| `quality-vs-sector` | The funnel's quality percentile (operating income over total assets within the sector), read from the run, never recomputed | 50 or more | 10 to under 33 | under 10 |

Free cash flow scales by proportion because Yahoo gives four years: with 4 known years 4 and 3 are ✅ and 2 is ⛔; with 5, 5 and 4 are ✅, 3 is ⚠️ and 2 or fewer ⛔; with 3, 3 and 2 are ✅ and 1 is ⛔. Fewer than 3 known years is `NoData` (`few-years`). Years with no figure are left out of the count, not counted as failures.
The margin trend needs at least 3 years with revenue, and Yahoo gives no revenue (INV-4), so for Yahoo-only stocks it says `no-revenue`; with only 3 margins at most 2 falls can be seen. A quality percentile from 33 to under 50 is ⓘ "around the average of its sector".

### Can it handle its debt? (`debt`)

| Key | Formula and inputs | ✅ | ⚠️ | ⛔ |
|---|---|---|---|---|
| `net-debt-ebitda` | `FunnelAccounts.Leverage` of the latest year: net debt (total debt minus cash, else the reported figure) over EBITDA (reported, else operating income plus depreciation) | net cash (reason `net-cash`), or under 2 | 2 up to and including 3 | over 3, or debt with an EBITDA that is not positive (`ebitda-not-positive`) |
| `dilution` | `FunnelAccounts.ShareGrowth`: yearly growth of the share count over 3 years, on a basis both years share (diluted, else outstanding) | under 1 % | 1 % up to and including 2 % | over 2 % |
| `payout` | Dividends paid over free cash flow of the latest year | under 70 % | 70 % up to and including 100 % | over 100 %, or a dividend with free cash flow that is not positive (`fcf-not-positive`) |

No dividend (a stored zero) is ⓘ `no-dividend`; a dividend figure that is missing is `NoData` (`no-dividend-data`). Europe often has no share count on the same basis: `no-shares`.

### Is it risky? (`risk`)

| Key | Formula and inputs | ✅ | ⚠️ | ⛔ |
|---|---|---|---|---|
| `max-drawdown` | The stored maximum fall from a peak over up to 10 years (total-return basis, [market-data.md §5](market-data.md)), with the years of history | always ⓘ (the page adds "would you sit through a fall like that without selling?") | | |
| `volatility` | The stored annualised volatility over the **median of the stocks of its region** that have stored risk figures; needs 30 of them (`few-region-peers`) | at most 1× | up to 1.5× | over 1.5× |
| `rise-12m` | Last stored close over the close a year earlier (the last on or before that day, at most 7 days before it), minus 1 | under 30 % | 30 % up to and including 60 % ("check you are not choosing it only for the rise") | over 60 % |
| `fall-12m` | The same move; the fall is its negative | under 20 % | 20 % up to and including 40 % ("check why it fell") | over 40 % |

Both 12-month lines are always shown: a stock that rose has a ✅ on the fall. They need a year of stored bars (`no-history`). The risk figures are in the quote currency, without conversion.

### Is the data reliable? (`data`)

| Key | Formula and inputs | ✅ | ⚠️ | ⛔ |
|---|---|---|---|---|
| `report-age` | Months (days over 30.4375, one decimal) from the latest year's **filing date** (`filed_on`, SEC and ESEF) to the as-of; a Yahoo year is aged from its period end and carries the note `approximate` | under 12 | 12 up to and including 18 | over 18 |
| `price-age` | The newest of the stored quote's time and the snapshot's price time, in whole days. ✅ when it is from the latest weekday up to the as-of day or the one before | the latest session or the one before | up to 7 days old | more than 7 days, or no price at all (reason `no-price`) |
| `origin` | One row, only when there is something to say, with `Notes` and always ⓘ | | | |

`origin` notes: `personal-use-source` (the latest year comes from Yahoo), `sector:draft-map` (Yahoo's labels mapped with the draft map), `sector:manual` and `sector:wikidata` (a SIC sector says nothing), `figure:<name>:<flag>` for the latest official year's figures flagged `derived`, `inferred`, `depreciation-only`, `fallback` or `ifrs18-break` (EBITDA, free cash flow, net debt, dividends, operating income, revenue, EPS, diluted shares), and `not-enough-data:<check>` for every `NoData` that is a shortage of data (not the funnel's region or evaluation).

### NoData reasons

`no-funnel-region` (the region is not ranked by the funnel: "this region does not enter the funnel yet"), `not-evaluated` (the latest run did not evaluate it), `not-in-funnel:<rule>` (the run left it out before valuing it, for example `excluded-financial`), `no-valuation:<reason>` (the run could not build a range: `negative-eps`, `few-eps-years`, `growth-unmeasurable`…), `no-quality`, `no-price`, `no-accounts`, `no-eps`, `negative-eps`, `no-history`, `few-pe-points`, `few-years`, `no-revenue`, `no-net-debt`, `no-ebitda`, `no-shares`, `no-dividend-data`, `no-fcf`, `few-region-peers`. For `NotApplicable` the reason is `financial`.

### The summary

Only counts, alerts first: alerts, warnings, fine, and the lines with no data. The information lines and the ones that do not apply are not counted as results. There is no overall colour, grade or label.

## 3. What the funnel and the checks share, and where they differ

Funnel results did not change: the shared code was extracted from `FunnelEngine` and `ValuationCalculator` first, and the existing funnel tests are the guard.

| Quantity | Shared code | Deliberate difference |
|---|---|---|
| The accounts | `FunnelAccounts.Normalise` (one row per year, latest year's currency), `AnnualAccountsView.PreferredPerYear` in the loader | none |
| Net debt over EBITDA, net cash, EBITDA not positive | `FunnelAccounts.Leverage` | the funnel excludes at **3 or more**; the check warns from 2 up to **and including** 3 and alerts **over** 3 |
| Share growth | `FunnelAccounts.ShareGrowth` | none (both: over 2 % is the line) |
| Free cash flow series | `FunnelAccounts.FcfWindow` | the funnel needs 4 of 5 (3 of 4); the check scales by proportion (section 2) and skips unknown years instead of failing the company |
| Price in the accounts' currency | `FunnelPricing.InAccountsCurrency` (funnel); the check converts the newest price with the same `FxTable.Convert` | the check uses the **newest** of the quote and the snapshot price, the funnel only the snapshot's |
| Own price-to-earnings history | `ValuationCalculator.OwnPeHistory` | the check averages it (3 points at least, 10 years at most) |
| Implied return, position | `ValuationCalculator.ImpliedReturn`, `Position` | the funnel prices at its own run; the check **reapplies today's price to the latest run's scenarios**, nightly instead of weekly |
| Quality percentile | read from `funnel_evaluations` | not recomputed |
| Age of the report | none | the funnel excludes on the **period end** (18 months); the check counts from the **filing date** for official years, as specified, so a filing two months after the year-end looks younger |

## 4. Parameters and versioning

`Market:Checks:*` binds to `CheckParameters`; each run stores it as JSON, a hash (`Hash()`, the first 16 hex characters of the SHA-256 of `Canonical()`) and a **version** that goes up when the hash differs from the previous run's. `HistoryWarmupPerRun` is not part of the hash (it decides what is loaded, not a result). An on-demand recompute uses the latest run's version, plus one if the configured parameters already differ. `/admin` says when the configuration no longer matches the latest run. The values are in section 10.

The **risk-free reference** is `check_reference_rates` (a fraction, a label of up to 120 characters, the date it is from, when it was set). `PUT /api/admin/market/checks/reference` accepts a rate from −5 % to 30 %, a label without control characters and a date that is not in the future and not older than two years; every setting is kept, and the action goes to the log (event 7122), not to `audit_log` (that is per family). A run stores the id, rate, label and date it used.

## 5. Storage

All global, in `Domain/Market` (the reflection test allowlists the namespace); migration `INV7Checks`.

| Table | Holds | Application role |
|---|---|---|
| `check_runs` | One row per run, written once at its end: the refresh run (unique), the funnel run it read, the parameters (JSON, hash, version), the reference it used, counts per region and level, stocks evaluated, level changes, timing | insert, select |
| `instrument_checks` | The current outcome of each check of each stock: level, reason, `detail` (JSON: figures, labels, notes), parameters version, the checks run (null when an on-demand recompute wrote it), as-of, computed at. Primary key (instrument, check key); index (check key, level) | ordinary data rights |
| `instrument_check_changes` | The history of levels: one compact row when a level changes (from, to, the main figure, the run or null). The first computation has no previous level; a check that stops applying ends as `None` | insert, select |
| `check_reference_rates` | The risk-free references, every one kept | insert, select |

`AppRoleGrants` revokes `UPDATE` and `DELETE` on the three append-only tables; `DatabaseRoleTests` proves it. A row of `instrument_checks` is rewritten **only when its level, reason, figures, labels or notes changed** (a night that changes little writes little, and an unchanged row keeps its old `computed_at`), by tracked EF only (the bulk operations are banned), in chunks, and a unique violation means another replica wrote the same stock first. The page's "computed" time is the newest `computed_at` of the stock's rows.

## 6. The run

- **Kind `Checks`** (`CheckJob`), scheduled **every night at 23:30 Europe/Madrid** (after the New York end-of-day window at 22:30 Madrid) and **queued by `FunnelJob` right after it publishes** (trigger `Scheduled`, also for a manual funnel run; a run already queued or running is enough). "Run now" in `/admin` is `POST /api/admin/market/runs {"kind":"Checks"}` (202, or 409 while one is queued or running, which is also the case just after a funnel run).
- **Universe**: active ordinary stocks (not receipts, funds, preference lines or shells) whose snapshot cap is at or above `Market:Fundamentals:MinMarketCapEur`, **every region**. The as-of is the run's window; nothing is read from a source.
- **Reads** (`CheckInputs`): the latest funnel run and its parameters (ranked regions, valuation horizon), the ECB rates, the reference, the median volatility per region, then per chunk of 250 stocks the accounts (own and official, as the funnel), the newest price, the run's evaluation of each, the stored risk figures, the flags of the latest official year's figure notes, and two closes a year apart plus the year-end closes (25 stocks at a time, reduced at once).
- **Writes** per chunk through `CheckStore`, then one `check_runs` row.
- **On demand**: after a page loads new daily history (`InstrumentDataLoader`, after the risk figures are recomputed) `CheckRecomputer` recomputes that stock's checks with the clock as as-of; a failure is logged as a code and never fails the page. The checks endpoint also computes a stock that has none stored (outside the universe, or before the first run), once.
- **History warm-up**: a phase of the nightly `Warmup` job (04:00 Madrid), **only with `Market:AllowPersonalUseSources` on**, loads up to `Market:Checks:HistoryWarmupPerRun` (100) stocks' history through the same single-flight `EnsureHistoryAsync` as the page, at Yahoo's lane pace: the global and regional "En el foco" lists of the latest run first, then the best ranked, skipping those whose newest bar is under 5 days old; ten failures in a row stop it. Event 7121 gives the counts.
- **Telemetry**: events 7119 (published: stocks, level changes, parameters version, duration), 7120 (not computed: a code) and 7121 (warm-up counts); ids, counts and technical codes only, never a symbol, a company name or a figure (a sentinel test).

## 7. "Before you place an order" (`OrderTiming`)

Computed live from the clock and the stock's **home market** (`home_mic`), never stored:

| Line | When |
|---|---|
| ⓘ `market-closed` | the market is closed (outside its hours, a weekend): "the order will execute at the opening: use a limit order", with the next opening |
| ⓘ `market-break` | the lunch break (Tokyo, Hong Kong, Singapore, Shanghai), with the reopening |
| ⚠️ `session-edge` | within the first or the last 15 minutes of the session (`SessionEdgeMinutes`) |
| ⓘ `hours-unavailable` | the market has no hours ("horario no disponible") |
| ⓘ `core-satellite` | always: individual stocks as 5 to 10 % of a portfolio |

There is no "available at your broker" line (no source). **`TradingHours`** holds the hours by market identifier code (US, the main European exchanges, Tokyo, Hong Kong, Sydney, Auckland, Toronto, Seoul, Singapore, Shanghai, Shenzhen, Taipei, India), with the lunch break where there is one, and `Market:TradingHours:{MIC}` overrides or adds a market without a release (`TimeZone`, `Open`, `Close`, `BreakStart`, `BreakEnd`). It is **not** `ExchangeSchedules`: adding a venue there creates an end-of-day window and Yahoo calls. The chiseled image has no tzdata, so `MarketTimeZones` gained built-in rules (tested hour by hour against the system zone over two years) for the Asian zones with fixed offsets, Toronto and Vancouver (the US rule) and Sydney and Auckland (southern summer time); another zone id needs tzdata in the image.
**Limits**: there is no holiday calendar (a holiday looks like a trading day) and a broker may route an order to another venue than the home market. The hours were written from public knowledge of each exchange: review them before relying on them.

## 8. API

Any signed-in member (global data); the administrator's are `PlatformAdmin`.

| Endpoint | |
|---|---|
| `GET /api/market/instruments/{key}/checks` | The lines (`key`, `question`, `level`, `reason`, `figures`, `labels`, `notes`), the summary (counts overall and per question), `beforeOrder`, the market, when it was computed, the parameters version, the funnel run and date, the reference. `404 instrument-not-found`, `404 checks-not-available` (not a stock). Stocks have the block `checks` right after the simulator in the page's `blocks` list (the page puts it in its side column, market-data.md section 4); the page loads it from this endpoint, and its sticky bar reads the counts from the same query |
| `GET /api/market/focus?noAlerts=&noDebtAlerts=` | Each item gets `checks` (the counts). The filters hide the companies known to have an alert (any, or in the debt question); **ranks stay as they are** and `hiddenByFilter` counts the hidden. A company with no stored checks is not hidden |
| `GET /api/market/instruments?noAlerts=&noDebtAlerts=` | The explorer search: the same filters, applied before the counts so the chips still add up; stock cards carry `checks` |
| `GET /api/admin/market/checks` | The thresholds and their hash and version (and whether the configuration changed since the latest run), the reference and the previous ones, the latest 12 runs, the stored counts per check, region and level, the `NoData` reasons per check, and the 20 stocks with most lines with no data |
| `PUT /api/admin/market/checks/reference` | Sets the reference (`rate`, `label`, `asOf`); `400 invalid-reference` |

A test fails on the words of advice in these answers.

## 9. MCP and `/admin`

`get_checks(key)` and the prompt `explain_checks(asset)` (`market.read`, [mcp.md](mcp.md)): a thin adapter over the same handler, stored results only, never open-world, no bank data (the SQL of the call is recorded and no bank table may appear), with the English `whyItMatters` of each line, the run's version and "information computed with fixed rules, not a recommendation". The prompt asks Claude to explain each Alert and Warn in plain words without telling the person what to do, and saves nothing. `analyze_asset` also reads the checks.

`/admin`, the funnel tab (INV-7 section): the thresholds and their version, the reference form with the previous settings, the latest runs, the counts per level for each check and region, the stocks and reasons most affected by "Sin datos" (the coverage to fix) and the **Run the checks** button.

## 10. Open question 23: the values used, for you to confirm

The thresholds are those of the design, all in `CheckParameters` and overridable under `Market:Checks:*`. **Please confirm or adjust them, and set the risk-free reference in `/admin`** (for example the 12-month Spanish Treasury bill yield, with its date): until one is set, `implied-return` compares only with 9 % and says so.

| Parameter | Default | | Parameter | Default |
|---|---|---|---|---|
| `GoodReturn` | 9 % | | `PayoutWarn`, `PayoutAlert` | 70 %, 100 % |
| `PeAboveAverage` | 30 % | | `VolatilityWarn`, `VolatilityAlert` | 1×, 1.5× |
| `PeHistoryMinPoints`, `PeHistoryMaxYears` | 3, 10 | | `MinRegionPeersForVolatility` | 30 |
| `FcfWindow`, `FcfMinYears` | 5, 3 | | `RiseWarn`, `RiseAlert` | 30 %, 60 % |
| `MarginTolerance`, `MarginWindow` | 0.5 points, 5 years | | `FallWarn`, `FallAlert` | 20 %, 40 % |
| `MarginFallsWarn`, `MarginFallsAlert` | 2, 3 | | `ReportWarnMonths`, `ReportAlertMonths` | 12, 18 |
| `QualityOk`, `QualityAverage`, `QualityLow` | 50, 33, 10 | | `PriceAlertDays` | 7 |
| `DebtWarn`, `DebtAlert` | 2, 3 | | `SessionEdgeMinutes` | 15 |
| `ShareGrowthYears` | 3 | | `CoreSatelliteMinPct`, `CoreSatelliteMaxPct` | 5 %, 10 % |
| `DilutionWarn`, `DilutionAlert` | 1 %, 2 % | | `HistoryWarmupPerRun` | 100 (not hashed) |

Not in the design and decided here, to confirm: `MarginTolerance` (0.5 points, so "stable" has a meaning), `MinRegionPeersForVolatility` (30), the proportion rule for free cash flow, and "no aplica" for banks and insurers on four lines.

## 11. Limits and caveats

- **Many lines will honestly say "Sin datos".** Yahoo gives at most four years and, in the measurements, no revenue or share count for many symbols, so margin trend, dilution and the price-to-earnings average are often missing outside the US and the ESEF register; Germany and Switzerland stay on Yahoo until ESAP. Japan, Asia-Pacific, Canada and Other are not ranked by the funnel: their valuation, implied-return and quality lines say so.
- **Daily history is loaded on demand**, so the price-to-earnings average, the fall, the volatility and the 12-month moves exist only for stocks that were opened or warmed up. **The volatility median is over the stocks of the region that have stored history**, a sample that is biased towards the ones people open and the focus lists.
- The price-based lines use the newest stored price, and the valuation lines the latest **weekly** run: between Mondays the range is up to a week old (its date is on the line).
- No holiday calendar: a price from before a holiday can look one session older, and "market closed now" does not know holidays.
- The trading hours should be reviewed; a broker may execute elsewhere.
- Accounts from Yahoo are for personal use: with `Market:AllowPersonalUseSources` off nothing is refreshed and the warm-up does nothing, and the `origin` line says the source.

## 12. Measurements

`CheckPerformanceTests` runs the whole job over **15,000 synthetic stocks in six regions** (more than the 14,625 stocks of the catalogue), after a funnel run, on a development laptop with a local PostgreSQL container: the **first run, writing every row, took 26.9 s**, and **a second run over unchanged data 6.9 s** (it writes nothing). The test process's working set grew by about **751 MB** in that measurement, mostly because the test harness then kept every log line, including each EF command with its batched inserts (the test now leaves the SQL text out, so the growth is smaller; it was not measured again). The process also runs the rest of the suite in parallel, so the test bound (2 GB) is loose on purpose. Production has the real universe and database: the first runs will tell.

## 13. Fixtures

Synthetic only (`tests/Mottainai.UnitTests/Application/Market/Checks/CheckData.cs`, the seeded universe of `FunnelHarness`); never commit a source's answer, a figure of a real company or a screenshot.

## 14. Status and what to check in production

Implemented and tested locally. ✅ only once, in production, a checks run has completed on its own after a Monday funnel run and the nightly runs have completed on their own, `/admin` shows the counts per level and region, the asset page of a ranked US stock and of a ranked European stock shows all five questions with their figures and thresholds, and from Claude `explain_checks` on a stock with alerts explains them without advice.

```sql
select as_of, evaluated, changed, params_version, duration_ms, funnel_run_id from check_runs order by as_of desc limit 8;
select check_key, level, count(*) from instrument_checks group by 1, 2 order by 1, 2;
select i.region, c.level, count(*) from instrument_checks c join market_instruments i on i.id = c.instrument_id group by 1, 2 order by 1, 2;
select check_key, reason, count(*) from instrument_checks where level = 'NoData' group by 1, 2 order by 3 desc limit 20;
select check_key, from_level, to_level, count(*) from instrument_check_changes where at > now() - interval '7 days' group by 1, 2, 3 order by 4 desc;
select kind, status, trigger, total, ok, error_code from market_refresh_runs where kind in ('Checks', 'Funnel') order by created_at desc limit 10;
```
