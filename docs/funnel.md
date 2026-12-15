# The weekly funnel: global rank, valuation range and focus movements (INV-6)

The sixth session of the investment path. A **deterministic weekly screen** turns the accounts, prices and sectors INV-4 keeps into a **global rank**, the **"En el foco" lists** (the best 30 per scope) with their **movements** from week to week, and
a **valuation range** per stock. It is information, not advice: the same rules for everyone, no family data, no model in the app (Claude reads the results over MCP, [mcp.md](mcp.md)). The page for it is INV-8 (section 13) and the warning checks are INV-7: this
session delivers the engine, its tables, the run, the API, five MCP tools and an administrator's view. The tables are global reference data ([ADR 0017](decisions/0017-market-data-global-reference.md)).

## 1. What was decided

| Decision | Why |
|---|---|
| **US and Europe are ranked; every other region is not, until `Market:Funnel:Regions` says so.** The Japan, Asia-Pacific, Canada and Other views exist and are empty | No coverage measurement exists for them (Yahoo answered 429 from the 25th call, so the 70 % gate was never measured, [sources §9.5](market-data-sources.md)); they have no official bulk source (INV-5), Yahoo's four years and no revenue, EBITDA or share count, thin LEI coverage (Hong Kong 25 %, Sydney 12 %, Toronto 1 %) and accounts often in another currency than the price. Widening is a setting, and `/admin` shows how many companies of each region reach each stage and why the rest fall |
| **The ranking uses the draft Yahoo-to-taxonomy map** | Sector percentiles and the financial and REIT exclusions depend on it. Each evaluation stores who classified the company, `/admin` counts the `no-sector` drops, and a person's correction still wins |
| **The per-index view ships empty** | `index_memberships` has no writer yet and the seed lists no members. The scope `index:<key>` works and answers an empty list |
| **No hysteresis yet** (open question 19) | The rank of **every** scored company is stored, not only the top 30, so a rule such as "leaves only below place 40" can be added without recomputing |
| **A run reads stored data only** | No source is called; a refresh failure cannot change a rank, and the run is minutes long |

## 2. What the data allows, and how each rule adapts

INV-4 measured that Yahoo gives **at most four annual years** and, on every symbol tried, **no revenue, EBITDA, diluted EPS or diluted share count** ([sources §9.4](market-data-sources.md)). Every adaptation is written into the evaluation
(`metrics`: the figure, its fiscal year, currency, source and **basis**).

| Need | What the screen does |
|---|---|
| Years of accounts | `MinYears` is 4, which is all Yahoo gives, so **a single missing year drops a company** (`Data: few-years`). Years in another currency than the latest are left out |
| Free cash flow | The reported figure, else operating cash flow minus capex. With four years the rule is **3 of 4**; with five or more, **4 of 5** (the requirement shrinks by the years that do not exist); the rule that applied is on the evaluation (`fcfRule: "3/4"`) |
| EBITDA | Reported, else **operating income plus depreciation** (`basis: operating-income-plus-depreciation`) |
| Net debt | Total debt minus cash (Yahoo's total debt includes leases, as an IFRS 16 EBITDA does), else the reported net debt |
| Share count | Diluted shares, else **shares outstanding**; the two years compared must be on the same basis, or the rule cannot be tested (`Data: shares`) |
| Earnings per share | The reported diluted figure, else **net income over the year's share count** (`basis: net-income-per-share-…`): it is not the diluted figure and says so |
| Price | The nightly job's batched quote stores the **price beside the cap** (`market_fundamental_snapshots.price`, `price_at`), because a venue with no calendar (Tokyo, Hong Kong, Sydney, Toronto) has no end-of-day quote. `MarketCapMaxAge` is **5 days**, so the Sunday and the Monday night (both before the Monday 06:00 run) can each read a quote again; a snapshot stored before INV-6 has no price and is read again once (then at the pace of `FailureBackoff`), and a full fundamentals fetch never replaces a cap that already has its price |
| The company's own price-to-earnings history | Needs the close at each fiscal year-end, and daily history is loaded on demand only. The run uses the stored bars when a stock has them and **falls back to the sector's current ratio** otherwise (`exitPeSource: own \| sector`) |
| Enterprise value | Computed as market cap (in the accounts' currency) plus net debt as defined above, not Yahoo's stored figure. Minorities and preferred shares are not stored and are ignored |

## 3. The screen

One run, one pass over the universe, all ranked regions together. The as-of instant is the run's window (a manual run: its creation), **never the clock**; every input is sorted by instrument key before it is read, every sort ends on the key and
the arithmetic is `decimal` (the roots are Newton iterations, not `Math.Pow`), so the same stored data and parameters always give the same result. A test shuffles the input and compares.

**Who is evaluated.** Every active stock of the ranked regions, plus every instrument the previous run evaluated (so an exit always has a reason). **One row per company**: stocks that share an issuer's LEI count as one; the representative is the one
with accounts, then the biggest cap, then the first by key, and the other classes stop at stage 0 (`Filter: share-class`, the representative's key as the value). A stock with no LEI is its own company.

A company stops at the first rule it fails. `Stage` is the stage it stopped at; **5 is scored**. `Reason` is **`Data`** (a figure the rule needs is missing) or **`Filter`** (it has the figures and fails the rule).

| Stage | Rule | Stops with |
|---|---|---|
| 0 Universe | Active; an ordinary share (not a receipt, fund or preference line); not a shell company; in a ranked region; not another class of the same company | `Filter`: `inactive`, `security-type`, `shell-company`, `region`, `share-class` |
| | A home symbol; a market cap known; cap in euros at least `MinMarketCapEur` (300 M); a price, at most `MaxPriceAgeDays` (7) old; at least `MinYears` (4) fiscal years; a sector | `Data`: `no-symbol`, `no-market-cap`, `no-price`, `stale-price`, `few-years`, `no-sector`; `Filter`: `min-market-cap` |
| 1 Exclusions | Not a bank, insurer or other financial, nor a REIT (the taxonomy's `funnel` flag); last fiscal year ended less than `MaxAccountsAgeMonths` (18) ago | `Filter`: `excluded-financial`, `excluded-reit`, `stale-accounts` |
| 2 Eliminatory filters | Free cash flow positive in `FcfPositiveYears` (4) of `FcfWindow` (5), or 3 of 4; **net debt over EBITDA below 3** (net cash passes, EBITDA not positive with net debt fails, a missing EBITDA is data); the share count grows **at most 2 % a year** over 3 years | `Data`: `free-cash-flow`, `net-debt`, `ebitda`, `shares`; `Filter`: `fcf-positive`, `net-debt-ebitda`, `dilution` |
| 3 Quality | **Operating income over total assets** of the latest year, as a percentile **within its sector** across the ranked regions ([spike §10](spike-fundamentals.md)) | `Data`: `operating-income`, `total-assets` |
| 4 Price | Free cash flow yield (free cash flow over market cap) and EV over EBITDA, each as a percentile within the sector. The cap and the EV are in the **accounts' currency**, converted at the ECB rate of the price's date | `Data`: `fx` (no rate), `free-cash-flow`, `ebitda` |
| 5 Score | `(QualityWeight × quality percentile + PriceWeight × price percentile) / (QualityWeight + PriceWeight)`, with the price percentile the mean of the two price percentiles: **0 to 100** | none |

**Percentiles** are the mid-rank: the share of the others that are worse plus half of the ties, 0 to 100, 50 for a set of one. Higher is better, except EV over EBITDA, where lower is. A company whose EBITDA is not positive (only possible with net
cash) is ranked last on that metric. **A sector with fewer than `MinPeers` (15) companies that have the metric is ranked against all of them, and the evaluation says so (`peerLevel: all`).** A company dropped at stage 4 still counts in the quality percentiles
of stage 3 (they are computed first, among everyone that passed stage 2).

**Rank.** The score descending, then the steadier free cash flow (lower coefficient of variation; a missing one last), then the instrument key: no two companies tie. **Past performance never scores**: no price history enters stages 2 to 5.

## 4. The valuation range ("rango de valoración")

For every company that passed the exclusions (so also for one that fails a filter) with positive earnings per share and at least `MinEpsYears` (3) years of them. It is a range from fixed rules, **not a forecast**.

- **Growth.** Base *g* is the growth of earnings per share from the **earliest year of positive earnings at least two years before the latest** to the latest, clamped to [−5 %, +12 %]. With no such year there is no range (`growth-unmeasurable`: an invented figure would take its place). Pessimistic is *g* − 5 points (not below −10 %), optimistic *g* + 5 points.
- **Exit price-to-earnings.** The company's **own** year-end history (the close at each fiscal year-end over that year's earnings, converted to the accounts' currency at the ECB rate of that day) when there are **at least three points**: its 25th percentile, median and 75th percentile, each capped by the sector's median current ratio × `ExitPeSectorCap` (1.5). Otherwise the **sector's** current ratio quartiles in this run. The 25th percentile goes with the pessimistic case, the median with the base and the 75th with the optimistic.
- **Value today** = earnings per share × (1 + *g*)^5 × exit ratio ÷ (1 + `DiscountRate`)^5 (9 %). The three values place today's price: `belowPessimistic`, `withinRange` or `aboveOptimistic`.
- **Implied return** = the yearly rate that takes today's price to the base scenario's **undiscounted** value in five years, plus the current dividend yield (dividends paid over market cap) when it is known. The discounted values only place the price; discounting the value again for the return would count the rate twice.
- No range comes with its reason: `no-eps`, `negative-eps`, `few-eps-years`, `growth-unmeasurable`, `no-price`, `no-exit-pe`. Everything is in the accounts' currency (the page converts for display).

## 5. The lists and their movements

Every view is the global rank filtered and numbered again: **no recomputation**. A scope is `global`, `region:Europe` (US, Europe, Japan, AsiaPacific, Canada, Other), `sector:technology`, `industry:software`, `region:US,sector:health` (or an industry), or `index:ibex35`, checked against the
regions and the taxonomy. The list holds `FocusSize` (30). **The global list takes at most `MaxPerSectorGlobal` (5) companies of a sector** (0 turns it off) so it is not one or two sectors; the other lists are uncapped.

**Movements** compare a list with the same list of the previous run (built with the parameters that run had): **Entered** (new rank), **Exited** (previous rank, the new rank or the stage it stopped at, and why) and **Moved** (from, to). The first run is all entries.

| Reason | When |
|---|---|
| `Score` | Its score, or the others', changed. Detail `sector-cap`: it would be in the top 30 but the cap pushed it out; `left-scope`: it is no longer in the scope |
| `Filter` | It fails a rule; the detail is the rule |
| `Data` | A figure a rule needs is missing; the detail is the rule (`not-evaluated`: the company was not evaluated this run at all) |
| `Params` | **The screen's parameters changed since the previous run: every movement of that run carries it**, with the original reason in the detail (`filter:dilution`) |

The movements of the **global list and each ranked region** are stored with the run (`focus_changes`); sector, industry, combined and index lists are **computed** from two stored runs when asked. Per company: **in focus since, runs in a row and times entered**, in the global list
and in its region's, from the stored movements.

## 6. The run

- **Schedule.** Run kind `Funnel` in the existing `MarketScheduler` ([market-data.md §3](market-data.md)): **Monday 06:00 Europe/Madrid**, one window planned once (the `ux_market_runs_window` index), the lease and catch-up of the other kinds. **"Run now"** in `/admin` is `POST /api/admin/market/runs {"kind":"Funnel"}` (202, or 409 while one is queued or running).
- **Reads** (one repeatable-read transaction): the instruments, symbols, snapshots (cap, price), classifications and current years of the ranked regions (and of the stocks the previous run evaluated), the ECB rates, the stored daily bars of the stocks that have any, reduced at once to the closes at their fiscal year-ends (25 stocks at a time), and the previous run's ranks.
- **Writes** one **immutable snapshot** in one transaction, in chunks of 1,000 rows: the run, every evaluation, the metrics of the ones that passed the exclusions, and the stored movements. A retry after the commit finds the snapshot by its refresh-run id (`ux_funnel_runs_refresh_run`) and publishes nothing twice. The run records its parameters (JSON, a hash and a **version** that goes up when the hash changes), the oldest and newest fundamentals and prices it read per region, and the counts per stage and region and per dropped rule.
- **Retention.** Every run keeps its evaluations (the rank of every company, the reason, the ratios, the percentiles, the valuation) and its movements. **`funnel_metrics` (the inputs with their years) are kept for the last `MetricsRetentionRuns` (26) runs.** INV-9's saved analyses and weekly comments will point at a run: those runs will join the spared ones in the same query (`FunnelPublisher.TrimMetricsAsync`).
- **Cost.** Measured on a development laptop with a local PostgreSQL container, over **15,000 synthetic companies in six regions** (more than the 14,625 stocks of the catalogue): the whole job (read, screen, publish) took **4.8 s** and the process grew by **148 MB** of working set; the engine alone, 0.6 s. The two tests that assert it (`FunnelPerformanceTests`) fail beyond 30 s and 3 minutes. Production has the real universe and the real database: the first run will tell.
- **Telemetry.** Log events **7108** (published: counts, version, duration) and **7109** (not published: a code); ids, counts and technical codes only, never a symbol, a company name or a figure (a sentinel test).

## 7. Tables

All global, in `Domain/Market` (the reflection test allowlists the namespace); migration `INV6Funnel`.

| Table | Holds | Application role |
|---|---|---|
| `funnel_runs` | One row per run: as-of, previous run, parameters (JSON, hash, version), as-of of the data per region, counts, timing | insert, select |
| `funnel_evaluations` | One row per company and run: region, country, sector, industry and who classified it, the stage, the reason, rule and value, the ratios, percentiles, score, `peer_level`, **global rank**, valuation (JSON). Indexed for each view (`run, global_rank`; `run, region, global_rank`; by sector and by industry; by instrument) | insert, select |
| `funnel_metrics` | The inputs of an evaluation (JSON): each figure with its fiscal year, currency, source, fetch time and basis, the free cash flow of each year of the window, the cap and the price with their dates | insert, select, **delete** (retention) |
| `focus_changes` | The stored movements: scope, company, change, ranks, stage, reason and detail | insert, select |

`AppRoleGrants` revokes `UPDATE` and `DELETE` on the first three and `UPDATE` on `funnel_metrics`; `DatabaseRoleTests` proves it. Also new: `market_fundamental_snapshots.price` and `price_at`.

## 8. API, MCP and `/admin`

All answers carry the run they come from and its **parameters version**. Names: "En el foco", "rango de valoración", "puntuación"; a test fails on the words of advice in any field, tool description or answer.

| Endpoint (any signed-in member; global data) | |
|---|---|
| `GET /api/market/focus?scope=&run=&noAlerts=&noDebtAlerts=` | The list: rank in the scope and globally, company (key, name, ISIN, **ticker, logo**), region, country, sector, score, percentiles, where the price sits in the valuation range, **the range itself (`range`: low, base, high and today's price, in the accounts' currency) and the date of the price (`priceAt`, null once the run's inputs are past retention)**, the implied return, the movement and the standing (since, runs in a row, times entered) in the global list and in its region's, the checks' counts and **the family's own "analysed on" mark (`analysis`, only for the app: MCP's tools never read it)**. The answer carries `data`: the age of the stored accounts and prices per region, **the regions the run ranks** (the page never guesses them) and the parameters a sentence quotes. `400 invalid-scope`, `404 no-funnel-run`, `404 run-not-found` |
| `GET /api/market/focus/changes?scope=&run=` | The movements against the previous run |
| `GET /api/market/runs` | `{runs, lastAttempt, indexKeys}`: the published runs, newest first; the status and time of the latest attempt to run the screen (a failed run publishes nothing, so this is what tells "failed" from "never ran"; never an error text); and the indexes that have members (the page hides the index scope while there are none) |
| `GET /api/market/instruments/{key}/funnel?run=` | The stage and why, the ratios and percentiles, the valuation range, the inputs with their years, the standing and the path through the last 12 runs, and the run's `data`. `404 region-not-ranked` for a stock whose region the run does not rank (a typed answer for the page; MCP refuses it with its own text), `404 not-evaluated` otherwise. The asset page loads it from its own block `funnel`, right after `checks`, in the page's side column (market-data.md section 4) |
| `GET /api/admin/market/funnel?run=` (platform administrator) | The runs, the parameters and their version (and whether they changed), the age of the data per region, the counts per stage and region, why the dropped were dropped (**`Data` first: the coverage to fix**), the top five of each region |

**MCP** (`market.read`, [mcp.md](mcp.md)): `get_funnel_status(key)`, `get_valuation(key)`, `get_focus_list(scope, run?)`, `get_focus_changes(scope, run?)`, `compare_with_sector(key)` (the company's figures against its sector's median and quartiles in the same run). Compact and columnar, each with the run date,
the parameters version and the line "a deterministic screen with fixed rules, not a recommendation"; none opens a source or reads bank data. The `analyze_asset` prompt tells Claude to use them for a stock.

`get_focus_list` and `get_focus_changes` also return `appLink`, `/market/focus?scope=…&run=…`, so Claude can point to the page (a top-level field: the tests read the rows by position).

`/admin` has the funnel under "Market data": the run to look at, its parameters, the stages by region, the drops by rule, the freshness of the data and the top of each region, and the **"Run the weekly funnel"** button.

## 9. Parameters

`Market:Funnel:*` (defaults below), all stored with each run; `Hash()` covers everything that changes what a run computes (not `MetricsRetentionRuns`).

| Parameter | Default | | Parameter | Default |
|---|---|---|---|---|
| `Regions` | US, Europe | | `MinPeers` | 15 |
| `MinMarketCapEur` | 300,000,000 | | `QualityWeight`, `PriceWeight` | 1, 1 |
| `MinYears` | 4 | | `FocusSize` | 30 |
| `MaxPriceAgeDays` | 7 | | `MaxPerSectorGlobal` | 5 (0 = off) |
| `MaxAccountsAgeMonths` | 18 | | `DiscountRate` | 0.09 |
| `FcfWindow`, `FcfPositiveYears` | 5, 4 | | `ValuationYears` | 5 |
| `MaxNetDebtToEbitda` | 3 | | `GrowthFloor`, `GrowthCap` | −0.05, 0.12 |
| `MaxShareGrowth`, `ShareGrowthYears` | 0.02, 3 | | `ScenarioSpread`, `PessimisticFloor` | 0.05, −0.10 |
| `MinEpsYears` | 3 | | `ExitPeSectorCap` | 1.5 |
| `MetricsRetentionRuns` | 26 | | | |

`Market:Fundamentals:MarketCapMaxAge` is now 5 days. The configuration binder appends to a default array instead of replacing it, so `Regions` has no default in the options: empty means US and Europe.

## 10. Open questions 17 and 22: the values used, for you to confirm

- **17, the parameters:** free cash flow positive in 4 of 5 years, **3 of 4 where only four exist (which is every company today)**; net debt over EBITDA below 3; the share count growing at most 2 % a year over 3 years; the discount rate 9 %. The numbers of the design, unchanged; what is new is how they adapt to four years and to missing figures (section 2).
- **22, the cap per sector in the global list:** **5**, on by default. Open question 19 (hysteresis): none, with the data stored to add it.

## 11. What is not here

- The warning checks (INV-7, [checks.md](checks.md)) are done: they read this screen's valuation range, quality percentile and rule outcomes from the latest run and never change them (their thresholds are a record of their own, so the funnel's parameters hash is untouched), and the funnel job queues a `Checks` run when it publishes.
- Japan, Asia-Pacific, Canada and Other are not ranked (section 1). Widening is one setting; the first run says which regions pass.
- The index lists are empty: nothing writes `index_memberships`. When something does, `index_memberships` is not versioned, so the movements of an index scope compare the previous run's ranks with today's membership: a company added to or dropped from the index shows as a score movement until the memberships carry their own history.
- Replaying the funnel "as it was known": official rows (INV-5) now carry `filed_on` and every version is kept, so the data to do it exists, but the run still reads the current rows only. What INV-5 part A changed in the results (not in the rules): a company can now have up to ten official fiscal years instead of Yahoo's four, and **share classes with no LEI are grouped by the official company they read** (`IssuerLei ?? company`), so GOOG/GOOGL and BRK-A/BRK-B are one company. The parameters are untouched. INV-5 part B adds the same for Europe: a company with ESEF reports can have up to ten official years, and the per-country coverage is on `/admin` (Germany and Switzerland stay on Yahoo until ESAP).
- A test of the strategy on past data, and any hysteresis.
- **The ranking rests on the draft Yahoo industry map** (INV-4 §9.6): measure it (`probe-fundamentals taxonomy`) before relying on sector percentiles. A person's correction wins.
- Accounts from Yahoo are for personal use: with `Market:AllowPersonalUseSources` off nothing is refreshed, but the stored data still ranks; the answers say the source.

## 13. The pages (INV-8)

Mostly frontend: no rule, source or parameter changed. The code is in `web/src/pages/market/focus/`, `blocks/funnel-block.tsx` and `explorer-filters.tsx`; the texts in `marketFocus.ts` (en, es).

**`/market/focus`, "En el foco".** Tabs "Explorar | En el foco". Top to bottom: the core/satellite reminder (5–10 % in individual stocks); the **scope** as selectors (region, sector, industry narrowed to the sector, and the index only when `indexKeys` is not empty; a sector and an industry are never together); the **week** (previous and next, a list of past runs, "Embudo del {date}", the parameters version, the age of the accounts and prices per region of the scope, an (i) of three sentences and a "How it is calculated" dialog with the five steps and the run's own numbers); the two **filters** ("Sin alertas ⛔", "Sin alertas de deuda"; they hide, the ranks do not change, "N hidden by the filter"); the **list** (a table with caption and column headers on a desktop, cards on a phone: rank, global rank when the scope is not global, movement ↑/↓/Nueva in grey with the words for a screen reader, logo, name, ticker, region and country, sector, the checks' counts, the score with its (i), the price against the valuation range as a neutral bar with an accessible sentence, the implied return, "in focus since" and weeks in a row (the region's standing in a plain regional list, the global one elsewhere, and it says which), the price with its date and the analysis mark); the **movements of the week** (entered, left with the reason in plain words, the five biggest moves; stored for the global list and each region, worked out for the others, and it says which); the fixed notes. The address holds `scope`, `run`, `noAlerts=1`, `noDebtAlerts=1`, so a link shows the other member the same view.

**States.** No run: "El primer embudo se calcula el lunes a las 06:00"; the last attempt failed: that, or "the previous one is shown" when there is a published run; a region the run does not rank: "Esta región aún no entra en el embudo" instead of a table; fewer than a full list: how many meet the rules; an invalid scope or week: refused without a request; offline: the last list that loaded, from `localStorage` (public data, without the family's marks, removed on sign-out), with its date.

**Reasons in words.** A movement's `reason` and `detail` become a sentence in `reasons.ts` (a `Params` detail is `reason:detail`, told inside "the screen's parameters changed (…)"): "bajó su puntuación", "ya no cumple: su deuda neta es superior a 3 veces su EBITDA", "faltan datos de caja libre", "el límite de 5 por sector la dejó fuera". The numbers come from the run's `data.parameters`. A test reads every rule code from `FunnelEngine.cs` and every valuation reason from `ValuationCalculator.cs` and fails until both dictionaries have a sentence.

**The asset page's block "Embudo y fundamentales"** (stocks, in the side column after the checks): where it stands ("Puesto 12 de 1.834", since when it is in focus of the global list and of its region), or why it is not ranked (the step and the rule in words; missing data says what); the percentile sentences (compared with all the companies when the sector had too few) and the ratios with fiscal year, currency, source and how they were got (derived, inferred); the valuation range as a bar with today's price, the implied return and where the exit ratio came from, with "a range calculated with fixed rules, not a target price" and an (i) with the formula; or the reason there is no range; and its rank over the last 12 runs (a chart with a gap where it was not ranked, and the table of the same numbers). A region the run does not rank says so.

**The explorer's filters** are in [market-data.md](market-data.md) section 6: chips and selects on a desktop, a "Filters (n)" sheet on a phone, all in the address; stock cards show the checks' counts and "En el foco · #12".

**Timing.** Every view above (the lists of a global, region, sector and region-and-sector scope, the movements of a stored and a computed scope, a stock's funnel, the runs and the searches by region, sector, industry and in focus) answers in under a second over the 15,000-company synthetic universe (`FunnelPerformanceTests`). The list of "in focus" for the explorer is built once per run and kept in memory.

## 12. Status and what to check in production

Implemented and tested locally. ✅ only once, in production, the first two weekly runs have completed on their own, `/admin` shows the counts per stage and region, the second run has movements with reasons, and from Claude `get_focus_list("global")` and
`get_focus_changes("region:Europe")` answer; and five companies of the global top 30 can be explained with `get_funnel_status`. INV-8 adds: on a phone and on a desktop, both members open `/market/focus`, read the global and a regional list of the latest Monday with its movements and reasons, use the filters, and open an asset page whose funnel block explains why the stock is, or is not, in the ranking.

```sql
select started_at, evaluated, scored, params_version, duration_ms from funnel_runs order by as_of desc limit 5;
select region, stage, reason, failed_rule, count(*) from funnel_evaluations where run_id = (select id from funnel_runs order by as_of desc limit 1) group by 1,2,3,4 order by 1,2,5 desc;
select scope, change, reason, count(*) from focus_changes where run_id = (select id from funnel_runs order by as_of desc limit 1) group by 1,2,3;
```
