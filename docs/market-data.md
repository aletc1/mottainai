# Market data: the asset explorer and the asset page (INV-1)

The first session of the investment path. It adds a **market explorer** (`/market`) and an **asset page** (`/market/:key`) in English and Spanish (the app's language switcher), backed by **global reference data**
([ADR 0017](decisions/0017-market-data-global-reference.md)): prices, histories, profiles and descriptions of public instruments, which belong to no family. It touches no banking, sync or
classification code. What was found about each source before building is in [market-data-sources.md](market-data-sources.md).

## 1. What was decided

| Decision | Why |
|---|---|
| The catalogue is the **Xetra and Börse Frankfurt "All tradable instruments" CSVs plus a curated seed** (`Infrastructure/Market/Seeds/market-seed.json`), behind `IBrokerCatalogSource`. Frankfurt adds the foreign shares Xetra does not list (≈12,900: Tokyo, Hong Kong, Sydney, Toronto…) | Trade Republic's catalogue is only reachable over its app's WebSocket, behind a bot-protection layer; the brief forbids circumventing it ([sources, section 1](market-data-sources.md)). A source that reads it can be plugged in later |
| The order is a **curated rank** shown as "orden curado", not popularity | No source here knows what is popular. The seed lists the editorial order; everything else follows by name |
| No derivative chips; "Con derivados" is hidden | No source for it. The column and the filter exist in the API and the data model so a catalogue that has them can fill them |
| **ETPs keep the full page whenever a quote exists** | A young ETF has a quote and a short history: blocks that need long history say "Sin datos: menos de N años de histórico". "Sin precio disponible" means no quote at all |
| Sources run in **separate lanes** | One source's 429 must not block the others: each has its own client, token bucket and health record |
| Yahoo is behind `Market:AllowPersonalUseSources` | Its endpoints are unofficial and its terms allow personal use. **Turn it off before opening the app to other families** |

## 2. Sources

| Source | Used for | Key | Default pace |
|---|---|---|---|
| Yahoo Finance (`v7` quote, `v8` chart, `v10` quoteSummary) | quotes, daily history with dividends, intraday, dividend rate / payout / next ex-date | none (a session cookie and crumb, in memory) | 60 / min |
| Finnhub (`profile2` by ISIN) | sector, country, logo, website of a company | `Market--Finnhub--ApiKey` | 50 / min |
| Financial Modeling Prep | the same, as a fallback | `Market--Fmp--ApiKey` | 10 / min |
| Wikidata + Wikipedia (REST summary) | "Sobre el activo": entity by ISIN (property P946) or a curated id, Spanish page, English as a fallback | none | 120 / min |
| ECB reference rates | € / $ conversion, day by day | none | 20 / min |
| OpenFIGI | ISIN → listing → Yahoo symbol | `Market--OpenFigi--ApiKey` (optional: a higher rate) | 20 / min |
| Deutsche Börse Xetra CSV | the catalogue (type, ISIN, mnemonic, currency) | none | 10 / min |
| Börse Frankfurt CSV | the catalogue's foreign shares and ETPs (same layout as Xetra's, 44 MB, read as a stream) | none | 10 / min |

- Every client is a typed `HttpClient` with its own `TokenBucketRateLimiter`, retries **GET only** (honouring `Retry-After`), no circuit breaker, and **no logging of the URL** (symbols and keys are in it).
- A parser that cannot read an answer fails with a technical code (`schema-changed`, `consent-wall`, `rate-limited`, `unauthorised`, `not-found`, `personal-use-disabled`…): that is how a source that changes its format is noticed. Health per source is kept in `market_source_health` and shown in `/admin`.
- A source with no key is "not configured": nothing fails at start-up.
- Yahoo quirk worth knowing: `range=max&interval=1d` **silently returns monthly or quarterly bars**. The client asks `period1=0&period2=<now>&interval=1d`, and the parser refuses any `dataGranularity` other than `1d`.
- Wikipedia text is CC BY-SA: the page address and the licence travel with it and the page shows them.

Keys live in Key Vault (`Market--*`, [infra.md section 12](infra.md)) or user-secrets locally, never in the repository.

## 3. How data gets there

**Scheduled** (`MarketScheduler` only enqueues rows in `market_refresh_runs`; `MarketRefreshWorker` runs them inside `ca-web`, like the S7 sync):

| Window | When | Does |
|---|---|---|
| `EndOfDay` per venue | venue close + `EodDelay` (30 min), trading days | batched quotes for that venue's active instruments; today's bar appended **only where history exists**; risk metrics recomputed |
| `Crypto` | 00:30 UTC | the same for the crypto seed |
| `Fx` | weekdays 16:30 Europe/Berlin | the ECB rates (the whole history on the first run) |
| `Catalogue` | Sunday 03:00 Europe/Madrid | Xetra CSV + Frankfurt CSV + seed → instruments, classes; vanished ones become inactive. **Both files or nothing**: a run on Xetra alone would retire every Frankfurt-only instrument |
| `Warmup` | 04:00 Europe/Madrid | profile and description of the `WarmupCount` first by order; INV-7 adds a bounded phase that loads the daily history of up to `Market:Checks:HistoryWarmupPerRun` stocks of the focus lists, only with `AllowPersonalUseSources` on ([checks.md](checks.md) section 6) |
| `Fundamentals` | daily 01:45 Europe/Madrid | INV-4: home symbols, market caps and company accounts (section 13) |
| `Gleif` | Sunday 04:30 Europe/Madrid | INV-4: the issuer LEI of every stock (section 13) |
| `Funnel` | Monday 06:00 Europe/Madrid | INV-6: the weekly screen, global rank, valuation range and focus movements, from stored data only ([funnel.md](funnel.md)) |
| `Checks` | nightly 23:30 Europe/Madrid, and queued right after each `Funnel` run | INV-7: the warning checks of every stock, from stored data only ([checks.md](checks.md)) |

Venues: XETR, BME, XPAR, XAMS, XMIL, XSWX, XLON, XNYS, XNAS, COMEX (overnight session), CRYPTO. Hours follow the venue's zone; daylight saving is handled by `MarketTimeZones` (a built-in EU and US rule when the image has no tzdata).

Mutual exclusion is the row, as in [ADR 0009](decisions/0009-sync-concurrency-control.md): `ux_market_runs_window (kind, scope, window_at)` makes a window plan once, `ux_market_runs_running (kind, scope) WHERE status='Running'` allows one run at a time, and the worker claims a row with a lease and an `xmin` concurrency token. A restart within `CatchUp` (6 h) still plans the windows it missed.

**On demand** (`InstrumentDataLoader`, single-flight per instrument and kind, so ten people opening the same page cause one fetch):

| What | When |
|---|---|
| Full daily history and dividends | the first time anyone needs it; back-filled when the last bar is older than the last completed session |
| Quote | only if the venue is open and the stored one is older than `IntradayTtl` (60 s) |
| Intraday | only while the venue is in session, cached 60 s; outside a session the last cached session is served; **never prefetched** |
| Profile, description, dividend figures | on first view, refreshed after `ProfileMaxAge` (30 days) |

Each is bounded by a wait on the page (15 s). On failure the page shows what is stored with its date and a notice in the interface language. Two replicas can fetch the same thing at once: writes are upserts by natural key and a unique violation is the other replica winning, so it is harmless.

An administrator can queue a run from `/admin` ("Market data"): `POST /api/admin/market/runs` answers 202, or 409 if the same kind and scope is already queued or running.

## 4. Classification of what an instrument is

`AssetClassifier` (one place, ordered rules): `Stock`, `Etp` (with an ETF / ETC / ETN mark), `Crypto`, `Index`, `Commodity`, `Cash`, `Other`. The curated seed wins; then the type the catalogue states; an ISIN starting `XC` is a commodity. **An unknown "Subyacente" becomes `Other`, shown in `/admin` as an issue and never guessed.** A class set by hand (`PUT /api/admin/market/instruments/{key}/asset-class`) is never overwritten by the weekly refresh.

`AssetPageBlocks` says which blocks of the page a class has, and the API returns that list so the page and the end-to-end tests share one truth:

| Class | Blocks |
|---|---|
| Stock | chart, simulator, **checks, funnel**, quote, risk, dividends, key data, annual accounts, about, analysis, catalogue |
| ETP | chart, simulator, quote, risk, dividends, key data, about, analysis, catalogue (an accumulating fund says so instead of showing dividend figures) |
| Crypto, index, commodity | the same without dividends (an index also says it cannot be bought) |
| Cash | about, catalogue (the text is the seed's own: rate and conditions) |
| Other | about, catalogue |

**Layout.** Every priced class opens with the price history and, right below it, the simulator ("¿Cuánto tendrías hoy?"): the API's order says so, and a test holds it. Under the header a **sticky bar** ("Cifras clave") keeps the price and its change, the open or closed market, the 52-week range and, for a stock, the checks' counts (alerts, warnings, fine: counts only, a link to the checks) in view while the page scrolls; it shows no check counts while they load. From the `xl` breakpoint (1280 px: below it the shell's navigation leaves too little room) a stock splits into a main column of about 60 % (chart, simulator, then the rest of the blocks) and a side column of about 40 % with the checks and the funnel; the side column scrolls with the page. On a phone, and in the DOM, the order is chart, simulator, checks, funnel, the rest. Pages without a checks or funnel block stay in one column, in the API's order.

## 5. Metric definitions

All from daily closes. Prices quoted in pence (Yahoo's `GBp`, on London lines) are stored in pounds, and so is a dividend rate in pence. A line whose exchange has no calendar has no end-of-day window: its history is refetched once a weekday has passed since its last bar and its quote once it is a day old. The **basis** is chosen on the page: *Con dividendos* uses the adjusted close, *Solo precio* the close. Figures are fractions. With the € / $ toggle they are **computed again from the series converted day by day** with the ECB rates (a return in dollars is not the return in euros, and the reference screens show gold's figures in euros); without rates they stay in the quoted currency and `currency` says so.

| Metric | Definition |
|---|---|
| Window | the whole history, up to 10 years back from the last bar |
| Year fraction | days ÷ 365.25 |
| Annualised return | CAGR over the window; "5 años" the same over 5 years (null with less) |
| Total return | last ÷ first − 1 over the window |
| Volatility | sample standard deviation of daily log returns × √252 |
| Max drawdown | largest peak-to-trough fall of the closes in the window |
| Best / worst year | calendar years; **the current year is excluded** |
| Worst 12 months | worst rolling 12-month return on month-end closes |
| Positive months | share of months with a positive return, from month-end closes |
| Return / risk | annualised return ÷ volatility |
| Dividend yield | the source's annual rate ÷ the price (a rate of 0,50 on a price of 20,00 is 2,5 %); the page also gives the sum of the events of the last 12 months |

**Simulator** ("¿Cuánto tendrías hoy?"): the initial amount and `years × 12` monthly contributions, each on the first trading day of its month, from `month of the last value − (years × 12 − 1)` through that month. Five years back from December 2026 starts in January 2022 and contributes 1.000 + 60 × 200 = 13.000. "Todo de golpe" invests the same total on the first day. Fractions of a unit are allowed. It is real history, not a projection. An asset with less history simulates what it has and says so.

**Currency conversion** (`currency=EUR|USD`): each daily point is converted at that day's ECB rate (the last rate before it on a weekend); the response says what the source quoted. Without rates the series stays in its own currency with the notice `fx-unavailable`.

## 6. API

All under `/api/market` (any signed-in member; global data, no tenant scope) and `/api/admin/market` (platform admin).

| Endpoint | |
|---|---|
| `GET instruments?q=&type=&derivatives=&noAlerts=&noDebtAlerts=&region=&sector=&industry=&inFocus=&page=&size=` | the explorer: `{items, total, counts}` (each item also carries `lastQuote`, the **stored** quote, never fetched for a list, `analysis`, the mark of the family's saved analysis, and for a stock `checks` (the counts) and `focus` `{rank, runId}`: its place in the latest run's global list "En el foco" when it is in it); ordered by curated rank then name; `size` ≤ 100; the counts follow `q`, `derivatives` and every filter below, not `type`, so the chips add up. **Filters (INV-8), all applied before the counts**: `noAlerts` and `noDebtAlerts` (INV-7), `region` (`US`, `Europe`, `Japan`, `AsiaPacific`, `Canada`, `Other`, case-sensitive; `idx (region, asset_class, is_active)`), `sector` and `industry` (taxonomy keys; an industry also fixes its sector so `(sector_key, industry_key)` serves it; an industry of another sector than `sector` is refused) and `inFocus` (the companies of the latest run's **global list**, built with `FocusLists.Build` so the cap per sector applies: not `global_rank <= 30`; read once per run and kept in memory). `region`, `sector`, `industry` and `inFocus` narrow the explorer to stocks, so the other types' chips go to 0; the two alert filters leave what has no checks (every other type) alone. `400 invalid-region`, `invalid-sector`, `invalid-industry` |
| `GET instruments/{key}?currency=` | the page: header, quote, risk (both bases, each with the `source` of the bars it was computed on), key data, dividends, about, catalogue, `blocks`, `notices` |
| `GET instruments/{key}/history?range=1D\|1M\|6M\|1Y\|5Y\|MAX&basis=&currency=` | the chart series; `1D` is intraday |
| `GET instruments/{key}/simulation?initial=&monthly=&years=&basis=&currency=` | the simulator (initial ≤ 10 M, monthly ≤ 1 M, 1–30 years) |
| `GET instruments/{key}/analysis?version=` | the family's saved analysis (latest, or a version) and its list of versions (INV-2, section 12); needs a family |
| `DELETE instruments/{key}/analysis/{version}` | any member deletes a version (soft delete, audited, antiforgery as every SPA write). **There is no endpoint that creates an analysis**: only Claude, over MCP, writes one |
| `GET status`, `GET runs`, `POST runs`, `GET issues`, `PUT instruments/{key}/symbol`, `PUT instruments/{key}/asset-class` | administration |

`{key}` is an ISIN or a seed key (`bitcoin`, `cuenta-remunerada`), checked by a route constraint (`marketkey`) and again in the handler. Errors are problem+json whose `title` is a technical code. Administrator actions are written to the log with ids and codes (events 7104–7105), **not** to `audit_log`, which is per family.

## 7. Running it

Local: the AppHost starts the web app with the scheduler and worker on; with user-secrets `Market:Finnhub:ApiKey` set (and Yahoo reachable) sign in as the platform administrator, open `/admin` and press "Refresh catalogue" and "Refresh FX rates". The explorer has the catalogue; an asset page loads its own history the first time it is opened.

Configuration (`Market:*`): `AllowPersonalUseSources`, `UserAgent`, `SchedulerEnabled`, `WorkerEnabled`, `EodDelay`, `CatchUp`, `IntradayTtl`, `PollInterval`, `Lease`, `LeaseRenewal`, `MaxAttempts`, `ProfileMaxAge`, `WarmupCount`, `FxCurrencies`, `Exchanges:{venue}:{TimeZone,Open,Close,Days}`, and per source `Sources:{name}:{BaseUrl,RequestsPerMinute,UserAgent}` (Yahoo also `CookieUrl`, Xetra and Frankfurt `PageUrl`/`CsvUrl`, Wikipedia `WikidataUrl`/`ArticleUrl`). The end-to-end stack points every source at `e2e/scripts/fake-market.mjs`.

Telemetry: meter `Mottainai.Market`; log events 7101 run failed, 7102 source down, 7103 source recovered (7104 and 7105 administrator actions, 7106 and 7107 the fundamentals phases, 7108 and 7109 the funnel). They carry ids, kinds, venue codes, source names, counts and technical codes only (a sentinel test in `MarketRefreshTests` guards it): no symbol list, price or exception message.

## 8. Adding a source

1. Declare what the source gives as an interface in `Application/Market` (the existing ones: `IMarketDataProvider`, `ICompanyProfileSource`, `IAssetDescriptionSource`, `IFxRateSource`, `ISymbolResolver`, `IXetraInstrumentSource`, `IFrankfurtInstrumentSource`, `IBrokerCatalogSource`) or implement one of them.
2. Write the client in `Infrastructure/Market/Sources` with a **pure parser** that fails with a technical code, and register it with `AddSource<TService, TImpl>(MarketSources.X)` in `MarketServiceCollectionExtensions` (its own client, limiter and health record; GET retries only; no URL logging).
3. Give it defaults in `MarketSourceDefaults` and, if it needs a key, a `Market--X--ApiKey` secret (add it to [infra.md section 12](infra.md)).
4. Tests: a **synthetic** fixture under `tests/fixtures/market/<source>/` shaped like the real payload (never a copy of one), and a parser test for the happy path, each failure code and a payload with a missing field.
5. Add it to the fake in `e2e/scripts/fake-market.mjs` if a page reads it.

## 9a. The two Deutsche Börse files and the seed's names

- Xetra and Frankfurt publish one layout (two preamble lines, a header, semicolons; `TradableInstrumentsCsv`). Only **active** stocks, ETFs, ETCs and ETNs are kept (bonds are most of the Frankfurt file, and a row marked `Inactive` or `PendingDeletion` is on its way out); the file is read line by line, never as one string. An ISIN both files list keeps Xetra's row.
- A **Frankfurt-only row has no currency**: Frankfurt's `Currency` is the venue's EUR, not the stock's, and the instrument would keep it. The first history load finds the real one. Its home market (`Primary Market MIC Code`, e.g. `XTKS`) is parsed but not stored (see below).
- **Pricing outside Europe and the US**: `YahooSymbolMapper` knows Tokyo (`.T`), Hong Kong (`.HK`, four digits), ASX (`.AX`), Toronto (`.TO`), Singapore (`.SI`), New Zealand (`.NZ`) and Korea (`.KS`), and an ISIN's country prefix points at them (`JP` → Tokyo…). A symbol already stored is never re-resolved: fix a wrong one with `PUT /api/admin/market/instruments/{key}/symbol`. These venues have no calendar, so they follow the "no calendar" rules of section 5. A company listed somewhere other than where it is incorporated (a Cayman company in Hong Kong) is still tried on its German line first: storing the home market and preferring it is not built.
- **Names and aliases** (`names` in the seed, `SeedName`): the exchange names are truncated ("SPACE EXPL.TECHS. CL.A"), so the seed may give an ISIN a readable name and search aliases without ranking it. Aliases are found by search and never shown; the exchange's own name is kept as an alias whenever a nicer name replaces it (the curated order's names too). They are folded into `search_text` at each catalogue run, so removing one from the seed drops it at the next run.

## 9b. An asset neither file lists

The catalogue is what Xetra and Frankfurt trade plus the seed, so a stock listed only elsewhere is not in it. When the explorer's search text is an ISIN and nothing matches, the page offers **"Look it up and add it"**: `POST /api/market/instruments/lookup {isin}` (`LookupInstrument`).

- The ISIN's check digit is verified first (`Isin.IsValid`), so a typo never reaches a source. An ISIN already known is returned as it is (and reactivated if a catalogue retired it).
- **OpenFIGI** (the existing `ISymbolResolver`) says what it is. Only a **common stock** or an **ETP** is added; a bond, a warrant or anything unknown is refused (`isin-not-supported`), never stored as "other". An ETP has no kind (ETF, ETC, ETN) because OpenFIGI does not say.
- The row is a normal `market_instruments` entry (key = ISIN, class from `AssetClassifier`, country from the ISIN prefix) with a `broker_catalog` row whose source is `isin-lookup`, so the weekly Xetra refresh neither touches nor retires it, and if Xetra later lists it the refresh adopts it. Its Yahoo symbol, currency and venue are found on the first view of the page, as for any instrument.
- **Global data** (ADR 0017): nothing records who asked. Two guards: `Market:IsinLookupsPerDay` (default 20 additions in a rolling 24 hours, 0 turns it off) protects the shared catalogue and counts what was stored, so a burst of requests racing past it can overshoot by at most the second guard; `RateLimits:MarketLookupsPerMinute` (default 10 per address, every attempt counts, found or not) bounds the calls to OpenFIGI. Neither is a quota per person. Errors are `invalid-isin`, `isin-not-found`, `isin-not-supported`, `lookup-limit-reached` and the source's own technical code.
- It is a POST (CSRF layers apply), an explicit click, never a side effect of a search. No log line carries the ISIN. Not on MCP: Claude's `search_instruments` still reads only what the catalogue holds.

## 9. What is not here, and why

- The 22,950-instrument catalogue (about 18,400 stocks and ETPs are here; what neither Deutsche Börse file lists is added on demand by its ISIN: section 9b), the exact top-20, the derivative chips and Trade Republic's Spanish sector and subtitle texts (sector comes from the catalogue or Finnhub's English label; a Spanish label map is not built).
- FMP is implemented from its documentation and has not been exercised against the real service.
- The "Abrir en Trade Republic" address form is unverified (`MarketLinks.BrokerUrl`): check it before relying on the button.
- Finnhub could not be reached from the development laptop (a network block), so profile coverage was never measured there.
- Dividends are shown in the currency of the events; the € / $ toggle converts the quote and the chart, not the dividend table.

## 10. Verifying against the reference screens

`dotnet run --project tools/Mottainai.MarketTools -- verify-reference [--reference file]` compares live data with the values read off the reference screens. The values are third-party: they live **only** in `.market-data/reference.json` (git-ignored) and never in the repository, tests or this page. "Up to the screens' time" means the last completed session at or before it; the 5Y window is the same calendar date five years back. A value outside tolerance is a finding to explain (window, basis, currency), not a number to tune. Tolerances: percentages ±0,3 pp, volatility ±0,5 pp, return / risk ±0,03, positive months ±2 pp, simulator ±1 %, prices ±0,5 %.

**Result of the first run (13 December 2026, two reference assets that have figures: a euro stock and a gold future quoted in dollars; last completed session 11 December).** The figures themselves are third-party and are not written here. What reproduces within the tolerances: the price, the day and 52-week ranges, the volume, the dividend rate, yield and payout, the point counts of the 5Y chart (exactly), the stock's annualised return, total return, best year, worst 12 months and positive months, and the simulator's start month and total contributed. What was explained, and what is still open:

| Difference | Finding |
|---|---|
| Gold's price, day range and 52-week range | The screens are in **euros**: the dollar future converted at the latest ECB rate matches within 0,5 %. The page's € toggle does the same, so euros are the default |
| Gold's risk figures | The reference computes them **in euros**: the 5-year annualised figure computed on the series converted day by day reproduces it, and the same figure in dollars does not. The page therefore computes risk from the converted series when it shows euros. The rest of the gap (annualised and total return) comes from the **start of the reference's window** (it reports a window of a few years where Yahoo has decades, and its first day cannot be told). **Open** for that part |
| "Years of history" | The reference prints the **window** (10), not the whole history; the page says "cifras de los últimos N años (hasta 10)" |
| Volatility and maximum drawdown (stock) | They match **month-end closes**, not daily ones (to within a tenth of a point of volatility, and the drawdown exactly); the daily closes give a higher volatility and a clearly deeper drawdown. **Decision: the application keeps the daily definition** (the standard one, and it shows the falls a daily series really has; a month-end series hides intra-month drops, so it understates the drawdown). It is not changed to match a screenshot. The ratio follows the volatility |
| Worst year (stock) | The reference's figure is milder than the previous year's last close to the year's last close, price only. Neither the first close of the year as the base nor dividends reinvested gives it. **Open, unexplained** |
| 5 years annualised (stock) | The reference is about a point below the daily figure over the same calendar window and a little below the month-end one. **Open, unexplained** |
| Previous close and the day's change | The reference's previous close is neither Yahoo's reported previous close nor the previous bar (which agree with each other): its quote was captured at another moment. Not reproducible |
| Simulator end values (stock) | Start month and total contributed match; the end values differ by two to three percent in opposite directions for the monthly and the lump-sum lines, which says the price at the first trading day of the start month differs slightly. **Open, unexplained** |
| Basis | The reference's history is **price**, not total return (its own footnote). The page's default basis is therefore "Solo precio"; "Con dividendos" is the toggle |

**Fixtures rule** (also in CLAUDE.md): everything under `tests/fixtures/market/` is synthetic. Never commit a Yahoo, Trade Republic, Finnhub, FMP, Wikipedia, OpenFIGI, ECB, Xetra or Börse Frankfurt response, the reference screenshots, or their numbers.

## 11. Production: done when

The catalogue is loaded and two scheduled end-of-day windows ran on their own. Counts only:

```sql
select kind, scope, status, trigger, total, ok, failed from market_refresh_runs order by created_at desc limit 20;
select asset_class, count(*) from market_instruments where is_active group by 1;
select source, consecutive_failures, last_error_code from market_source_health;
```

## 12. Claude's analysis and market information for Claude (INV-2)

The second session of the investment path. **The app calls no model**: it gives a family's own Claude, connected over MCP, the market information of this page, offers it a prompt, and has a block on the asset page
that shows what Claude saves. Claude does the reasoning, the person decides. The tools, scopes, prompt and security model are in [mcp.md](mcp.md); the reasons for a direct save in [ADR 0018](decisions/0018-mcp-direct-save-of-analyses.md).

- **The block** `analysis` is in `blocks` for **every** asset class, after `about` (`AssetPageBlocks`), so the API remains the one list the page and the end-to-end tests share. Empty: "Todavía no hay análisis. Pídeselo a Claude:" with the instruction
  to copy ("Analiza Iberdrola (ES0144580Y14) con Mottainai") and a line on connecting Claude (Account → Connected apps). Filled: the sections, who saved it and with which client, "Datos de la app del {date}" (the last day of history
  the analysis saw, from the stamped context), "Versiones anteriores" (list and view), **Delete** (confirmed, any member, audited) and the fixed note "Texto escrito por Claude a petición de tu familia. Información general, no asesoramiento."
  **Out of date** after 90 days by the family's calendar, or when the asset class changed since it was saved: a notice with the same instruction (`AnalysisFreshness`, one rule for the page, the explorer mark and the tools).
- **Text** is plain text with minimal markdown (bold, bullet and numbered lists). The SPA renders it with `PlainMarkdown`, which builds React elements from text: no HTML, no links, no images.
- **The explorer card** carries "Analizado el {date}" or "Análisis desactualizado" from the search answer (one query over the page's ids; no call per card).
- **Table** `instrument_analyses` (tenant data under the global filter, one row per version): `sections` and `context` are `jsonb`; the context is stamped by the server from **stored** data (it never fetches): quote source and time, risk
  as-of date per basis, first and last stored bar and its source, asset class. A delete sets `deleted_at` (filtered explicitly in each query: a second global filter would replace the tenant one); a version number is never reused;
  a unique index on `(tenant_id, instrument_id, version)` makes two racing saves take different numbers (the loser retries once). The 21st live version hides the oldest (soft delete, the row stays).
- **Schema** version 1: `summary`, `performanceAndRisk`, `whatToWatch` required; `income`, `openQuestions` optional; lengths 800, 1,500, 1,200, 600, 800; unknown fields refused and verdict-like ones (`recommendation`, `verdict`,
  `buy`, `sell`, `target...`, `allocation`...) refused by name; a language code such as `es` or `en-GB`. **Version 2 (INV-7b)** adds the questions of the long-term checklist that only reading can answer: `businessModel`, `moat`, `growthRunway`, `capitalAllocation`, `risks` and an optional mark for each (`evidence`, `concern`, `unclear`); a superset of version 1, and rows saved as version 1 read as before ([mcp.md](mcp.md), [checks.md](checks.md) section 15). INV-9 keeps the weekly comment, the comparison and the "out of date" rules.
- **No bank data**: the investment tools send only market and analysis requests. A test records the SQL of every one of them and fails if a bank or classification table appears.
- **Status**: implemented and tested locally. ✅ only once, from Claude connected in production with the new scopes, "Analiza Iberdrola con Mottainai" (or the `analyze_asset` prompt) uses the tools, shows the analysis, saves it after
  the person agrees, and the asset page shows it to both members; and a connection made before this release still works and lists the 21 finance tools until it reconnects.

## 13. Company accounts, home market and regions (INV-4)

The fourth session of the investment path gives **every stock of the catalogue** a home market, a region, a sector and, where a source has them, annual accounts. It is the common layer the ranking of INV-6 will read.
What was measured before building is in [market-data-sources.md](market-data-sources.md) section 9; [ADR 0017](decisions/0017-market-data-global-reference.md) lists the new tables.

**What was decided, after the first measurements**

| Decision | Why |
|---|---|
| **Official bulk sources carry the US and Europe (INV-5); Yahoo, call by call, carries Germany, Switzerland and the smaller regions** (Japan, Asia-Pacific, Canada, other) | ~20,000 symbols cannot be asked one call a minute; SEC `companyfacts` and ESEF are files. Germany and Switzerland are not on the ESEF index until ESAP (July 2027). The tables have a `source` column and the official source wins where both have a company |
| **"En el foco" (INV-6) ranks US + Europe only** | It is what the data can support. Japan, Asia-Pacific and Canada keep their home market, sector and the accounts block, and are not ranked |
| **SIC (US classification) and Wikidata move to INV-5** | The classifier is an ordered list (manual, Yahoo, SIC, Wikidata), so they slot in without change. INV-4 has manual and Yahoo |

**Home market and region.** `market_instruments` gains `home_mic` (+ `home_mic_origin`: `Frankfurt`, `Figi`, `IsinPrefix`, `Manual`), `region` (`US|Europe|Japan|AsiaPacific|Canada|Other`), `security_type` (OpenFIGI's), `issuer_lei` and
`issuer_origin`. The home MIC is Börse Frankfurt's *Primary Market MIC Code* (kept even when Xetra's row wins the instrument), else the ISIN prefix; a person's value is never overwritten. The region follows the home market, not the ISIN
(`HomeMarkets`: MIC → region, OpenFIGI exchange codes, Yahoo suffix; `Market:HomeMarkets:{MIC}` overlays it). A MIC the table does not know is `Other`.

**The home line.** A stock is priced on the line of its home market (`YahooSymbolMapper.Candidates` takes the home market first). The nightly run gives a stock with no Yahoo symbol one (OpenFIGI listings, each candidate checked with a batched
quote) and moves a stock whose symbol came from OpenFIGI but sits on another line (the German one) to its home line when that answers; the move resets the stored series (`InstrumentSeries.ResetAsync`, shared with the administrator's symbol
override). A curated (`Seed`) or `Manual` symbol is never touched.

**Share classes** are grouped by the issuer's LEI, from GLEIF's ISIN to LEI file (weekly, `Gleif` run, the whole file streamed to a temporary file and reduced to our ISINs). An administrator can set a LEI by hand or "same company as <key>" (`PUT
api/admin/market/instruments/{key}/issuer`); a LEI set by hand is never replaced. Depositary receipts, funds and preference lines are not in the universe (OpenFIGI security type).

**Fundamentals** (`market_fundamental_years`, `market_fundamental_snapshots`): one row per instrument, fiscal year and source; one nullable column per figure (revenue, operating income, net income, free cash flow, debt, cash, net debt, diluted shares and
more), in the accounts' currency, with `source`, `fetched_at` and `last_confirmed_at`. **A past year is never overwritten**: a changed value marks the old row `superseded_at` and inserts a new one; an unchanged one only moves
`last_confirmed_at`; a figure a later answer lacks is carried over. **INV-7b added two figures, `pretax_income` and `income_tax_expense`** (migration `INV7bTaxFigures`): they give a company's own tax rate to the ROIC check, which uses 25 % labelled `notional-tax` where they are missing. SEC: `IncomeLossFromContinuingOperationsBefore…`, `IncomeTaxExpenseBenefit`; ESEF: `ifrs-full:ProfitLossBeforeTax`, `IncomeTaxExpenseContinuingOperations`; Yahoo: `PretaxIncome` and `TaxProvision` (**names not measured yet**: a name Yahoo does not know comes back as an empty entry, which is a missing figure; measure with `probe-fundamentals` before relying on them). The same migration makes the SEC bulk pass due again and sets the ESEF reports to be read again, so the new figures arrive inside those jobs' own time budgets. The fiscal year is the calendar year of the period end, except an end in the first seven days of January (52/53-week years), which belongs to the year before. A missing figure
is "Sin datos", never zero. Yahoo's annual series gives **at most four years** and, in the measurements, no revenue or diluted share count for the symbols tried: the page shows what there is.

**Classification** (`instrument_classifications`): the application's taxonomy (11 sectors, 63 industries, embedded `taxonomy.json`; keys, never names) filled from Yahoo's labels through `yahoo-industry-map.json`. **That map is a draft built before Yahoo
could be measured** (see the sources report): it needs the review of section 9.6 before the ranking uses it. A person's correction (`PUT/DELETE api/admin/market/instruments/{key}/classification`) always wins and a refresh never overwrites it. The explorer card
shows the sector in the interface language and the asset page says who classified it.

**The price beside the cap** (INV-6): the batched quote that gives the cap also stores its price and time (`market_fundamental_snapshots.price`, `price_at`), which is what the funnel prices a stock with.

**Universe and refresh.** The universe is active ordinary stocks (not funds, receipts, preference lines or SPACs) with a home symbol and a market cap at or above `Market:Fundamentals:MinMarketCapEur` (300 M€ by ECB rate; a currency with no ECB rate is
"unknown" and stays out). The `Fundamentals` run works in phases inside `RunTimeBudget` (70 min): home symbols, market caps (50 a call), then accounts ordered **results just published first, then never fetched (biggest first), then the stalest**; what the budget
does not reach is first tomorrow. A refusal (429, the switch off, no network) ends the phase and the run reports what it did; a failing symbol is left alone for `FailureBackoff`. **The personal-use switch governs fundamentals exactly like prices.** On demand,
opening a stock fetches its accounts if never fetched or older than `StaleAfter` (7 days), single-flight, behind the same switch; a failure shows the stored data with a notice.

**The page and Claude.** Block `annualAccounts` (stocks only, after `keyData`): the last five fiscal years of revenue, operating income, net income, free cash flow, net debt and diluted shares, in the accounts' currency, or in the page's currency converted at
each year-end's ECB rate (shares never); source, date, "Source for personal use" when it is Yahoo. MCP `get_fundamentals(key)` (`market.read`, [mcp.md](mcp.md)) returns the same, columnar. `/admin` shows coverage per region and source (stocks, with a symbol, with a cap, in the universe,
without sector, with four years) and has buttons for both runs and forms for the two overrides.

**Config** `Market:Fundamentals:{MinMarketCapEur,Regions,StaleAfter,MarketCapMaxAge (5 days since INV-6),EarningsPriorityWindow,FailureBackoff,RunTimeBudget,SymbolsPerRun,SymbolMigrationsPerRun,MarketCapsPerRun,MaxFetchesPerRun}`; the lane `Market:Sources:yahoo-fundamentals` (12 a minute,
its own health record, the same cookie jar as Yahoo); `Market:Sources:gleif`; the ECB currency list grows (CNY, INR, BRL, ZAR, MXN, PLN and more). The FX job loads the full history again when a configured currency has no rate stored.
Events 7106 and 7107 (counts and technical codes only).

**Status**: implemented and tested locally. ✅ only once, in production, the nightly run has covered the universe without intervention and `/admin` shows the coverage per region:

```sql
select kind, status, total, ok, failed, error_code from market_refresh_runs where kind in ('Fundamentals','Gleif') order by created_at desc limit 10;
select region, count(*) filter (where is_active) as stocks, count(*) filter (where home_mic is null) as no_home_market from market_instruments where asset_class = 'stock' group by 1;
select source, count(distinct instrument_id) as instruments from market_fundamental_years where superseded_at is null group by 1;
```

## 14. Official accounts: the SEC (INV-5, part A)

INV-5 adds the official bulk sources INV-3 measured: the SEC's `companyfacts` for the US (this section, part A) and the ESEF reports on filings.xbrl.org for Europe (part B, section 15). They fill the same figures INV-4 introduced, with the
**publication date of every figure**, up to **ten fiscal years**, and the **text of the annual report** for Claude. Yahoo stays for caps, prices and snapshots, and for Germany, Switzerland and the smaller regions.

**Official accounts belong to a company, not to an instrument.** New global tables (ADR 0017): `official_companies` (source `sec`/`esef`, identifier = ten-digit CIK or LEI, name, region, SIC, tickers, size, state), `official_source_state` (what the bulk
file and the daily index have done), `official_filings` and `filing_sections` (the text). `market_fundamental_years` gains a nullable `company_id` next to a now-nullable `instrument_id` (a check says exactly one is set), and
`market_instruments` gains `official_company_id` + `official_link_origin` (`Ticker|Figi|Lei|Manual`). Two share classes of one company therefore read the same years, and **a company with no instrument in the catalogue is stored, counted and not ranked**
(no instrument is ever created from the SEC's list). Readers take the rows of the instrument **or** of its company; `AnnualAccountsView.PreferredPerYear` picks, per fiscal year, `sec`, then `esef`, then `yahoo-fundamentals`.

**Publication date and "as known on X".** Each official row version carries `filed_on`, `accession`, `form` and `date_basis` (`filed`; ESEF later `published` or the conservative `date-added`) and `figure_notes` (per figure: the concept, the original unit and conversion, flags). The
builder (`OfficialYearsBuilder`) replays a company's facts filing by filing in ascending `(filed, accession)` and emits a new version of a fiscal year only when its values change: a restatement adds a row and supersedes the old one, which stays. "As known on X" is the version with the latest
`filed_on ≤ X`. INV-6 still reads the current rows.

**Reading the facts.**

| Rule | |
|---|---|
| Fiscal year | `FiscalYears.Of(period end)`, never the SEC's `fy`/`fp`. An annual flow lasts 330–400 days and ends within 7 days of the year end; an instant lies within 45 days of it; the three-month facts inside a 10-K are ignored |
| Forms | Only annual forms: 10-K, 20-F, 40-F, their `/A` amendments and 10-KT |
| Concepts | `us-gaap-concepts.json` (embedded): an ordered candidate list per figure, with INV-3's changes (debt = non-current + current + short-term borrowings; leases apart, `debt_includes_leases = false`; plain `Depreciation` last and flagged `depreciation-only`) |
| Zeros | A missing dividends-paid figure is 0 only when the year has a cash-flow statement, a missing debt figure is 0 only when it has a balance sheet; both flagged `inferred`. EBITDA, free cash flow and net debt are `derived` |
| Units | A fact in another currency is converted with the ECB rate of the period end; no rate means the figure is missing, never guessed |
| Years | At most 10 per company; a figure that is not there is "Sin datos", never zero |

**The run.** `SecJob` (`MarketRunKind.Sec`, nightly 03:05 Madrid in the existing scheduler, `Market:Sec:RunTimeBudget` 60 min, resumable) works in phases: **universe** (the tickers file and each new company's `submissions` record; listed on a US exchange, an operating company with
an annual report in the last 18 months, a common listing: `SecUniverseRules`), **facts**, **link and classify**, **text**. Facts are one of two passes: when no full pass has run in `ReconcileEvery` (90 days; the first night is one) the bulk `companyfacts.zip` is read **in
ranges, one company at a time, never to disk** (`HttpRangeStream` + `ZipArchive`; if a server stops honouring `Range`, the file is downloaded only after a free-space check and deleted afterwards), skipping companies already read since the pass began, so a night the budget cuts short continues the next. Otherwise the **weekly
pass**: the EDGAR daily index of the days up to a week ago (`IndexLagDays`) names the companies that filed an annual report and only those are read again, plus any company never read. Only this job calls the SEC (no on-demand fetch anywhere), and one run of a kind
executes at a time, so the 10-a-second ceiling holds (the lane is 480 a minute, 8 a second). A 403 on the daily index of a day with no file is an expected gap; a 403 anywhere else is the SEC refusing us and ends the run (`rate-limited`). **Without `Market:Sec:UserAgent` the
scheduled run does nothing and an administrator's run ends `not-configured`; the contact is never logged or printed.**

**Linking and size.** A company is linked to a US stock by its normalised ticker (`BRK.B`, `BRK-B` and `BRK/B` are one) against the stock's Yahoo symbol, else by OpenFIGI for stocks with no symbol (the composite US listing; `FigiLinksPerRun` a night); a link set by a
person is never replaced. **Share classes with no LEI are grouped by the official company** in the funnel (`IssuerLei ?? company`): GOOG and GOOGL are one company, as are BRK-A and BRK-B. An unlinked company's size is `dei:EntityPublicFloat` (basis `public-float`), else its latest revenue in euros
(basis `revenue`): never called a market cap, because without an instrument no market cap exists. Stocks with official accounts go to the **end** of Yahoo's accounts queue, so Yahoo's lane is spent where no official source reaches.

**Classification.** SIC maps to the taxonomy through `sic-map.json`; the order of authority is manual, Yahoo, **SIC**, Wikidata (INV-5 part B, section 15). A person's correction is never overwritten.

**Report text.** The latest **two** annual filings of each *linked* company, cut into 10-K Items 1 (business), 1A (risk factors) and 7 (management's discussion) by the longest stretch after each item line (`TenKSections`), as plain text (`HtmlToText`, streamed, never rendered). A 20-F or 40-F has no such items and says so. Older filings are deleted. The text is third-party text, untrusted wherever it
travels (below).

**The page and Claude.** The `annualAccounts` block shows the **last five years with "see all" up to ten**, each year with its source ("SEC 10-K · filed on …", "Yahoo · personal use"), gross profit, EBITDA and diluted EPS beside the INV-4 figures, and a dagger on figures built from others (inferred, derived,
depreciation-only…). `PersonalUse` is now true when **any** year shown comes from a personal-use source. MCP `get_fundamentals` is columnar with the same years, `source`, `filedOn` and a `flagged` map. New tool **`get_filing_sections(key, section?, query?, part?)`** (`market.read`, read-only): with
no section it lists the latest filing's sections (labels fixed by the application, never the report's own heading lines); with one it serves it in parts under a token budget; with `query` it ranks passages by words. Every answer carries form, accession, filing date and link, and the text is inside `FilingText` (`trust: "untrusted"`).
The `analyze_asset` prompt reads Items 1A and 7 and quotes them with their date. [mcp.md](mcp.md).

**`/admin`, tab Company accounts.** The **Refresh SEC accounts** button, and a section with, per source and region, companies, linked, waiting for the IFRS map, those with 4/5/10 years and the figures present in their latest year; the biggest 25 unlinked companies per region; the progress of the bulk pass and of
the index; and **Yahoo against the official accounts** for the stocks that have both (same year and currency): per figure the pairs and the share within ±2 %, and the five worst differences. Debt figures are left out of the comparison (Yahoo counts leases).

**Config** `Market:Sec:{UserAgent,DataBaseUrl,ArchivesBaseUrl,RunTimeBudget,BulkBlockBytes,ReconcileEvery,ProfileMaxAge,TickersMaxAge,IndexLagDays,IndexDaysPerRun,CompaniesPerRun,TextsPerRun,FigiLinksPerRun,MaxDocumentBytes}`; the lane `Market:Sources:sec`. The secret is `Market--Sec--UserAgent`
([infra.md](infra.md)). Events 7110–7113 (phase counts, stopped code, text counts, link counts; ids, counts and codes only).

**What this changes in the funnel** (a change of results, not of rules): companies whose Yahoo history was too short now have up to ten official years; share classes of one US company are one company. The rules and the parameters are untouched; the changes worth considering once the first runs are measured are listed in the pull request, not applied.

**Fixtures** under `tests/fixtures/fundamentals/sec/` are invented; the e2e fake SEC (`e2e/scripts/fake-market.mjs`) serves one invented company. Never commit an SEC payload, a company list, a figure or report text.

**Status**: part A implemented and tested locally. ✅ only once, in production, the first bulk pass has completed, `/admin` shows the SEC coverage and a linked US stock's page shows SEC years with their filing dates:

```sql
select source, count(*) as companies, count(*) filter (where in_universe) as in_universe from official_companies group by 1;
select source, count(distinct company_id) as companies, count(*) filter (where superseded_at is null) as current_rows from market_fundamental_years where company_id is not null group by 1;
select kind, status, total, ok, failed, error_code from market_refresh_runs where kind = 'Sec' order by created_at desc limit 10;
select pg_size_pretty(pg_total_relation_size('filing_sections')) as text_size, pg_size_pretty(pg_total_relation_size('market_fundamental_years')) as years_size;
```

## 15. Official accounts: Europe, ESEF and Wikidata (INV-5, part B)

Part B reuses everything part A built (company-keyed rows, the builder that replays facts filing by filing, the store, the readers, the page and MCP) and adds the European register, **filings.xbrl.org**, which publishes every ESEF annual report of the EU/EEA issuers as xBRL-JSON. No key and no contact are needed. Germany and Switzerland are **not on the register** until ESAP (July 2027): they stay on Yahoo and `/admin` says so per country.

**The register.** `IEuropeanFilingsSource` (`FilingsXbrlOrgSource`, lane `xbrl-org`, 120 a minute; GET only; never logs a URL): the JSON:API index (`/api/filings`, `include=entity`, `sort=date_added`, filter operator **`ge`** on `date_added`, pages of up to 1,000) and one report at a time. A report is read forward-only with `Utf8JsonReader` over a pooled buffer (`PooledBody`: size counted by bytes read, `Market:Esef:MaxReportBytes` 96 MiB, never written to disk); only non-dimensional facts of mapped concepts and the tagged note blocks are kept. Index entries carry the report path, which `EsefUrls` accepts only as a plain path on the register's own host (anything else is dropped, so an address built from the register's data can never point elsewhere).

**Reading the facts.** xBRL-JSON period convention: the end is exclusive, an instant is written as the next day and a `00:00` time subtracts one day; units `iso4217:EUR` → `EUR`, `iso4217:EUR/xbrli:shares` → `EUR/shares`, `xbrli:shares` → `shares`. The concept map is `ifrs-concepts.json` (embedded) with the same figure names as the US map: **debt** = non-current + current borrowings, **leases apart** (`debt_includes_leases = false`), plain depreciation flagged `depreciation-only`. Company extensions are never guessed: `esef-extension-map.json` (embedded, **empty on purpose**, keyed by LEI) is where a person maps a large issuer's own concept. Flagged fallbacks, all labelled in `figure_notes`: operating income = profit before tax + finance costs (`fallback`, `derived`); diluted shares = net income of the owners / diluted EPS (`derived`, `net-income-over-eps`). **IFRS 18** replaces the income statement for fiscal years from 2027: those rows carry `ifrs18-break` until the map is revisited.

**Publication date.** `date_basis` is `published` when the report says when its issuer published it, else the **conservative** `date-added` (the day the register received it). The accession is `esef:{report id}`. Every ESEF report holds two columns, so a report read on its own would repeat the previous year's figures: **the store skips a version identical to the stored previous one**, and reports are built and stored one at a time per company in ascending order.

**The run.** `EsefJob` (`MarketRunKind.Esef`, nightly 04:10 Madrid, `Market:Esef:RunTimeBudget` 60 min, resumable; `official_source_state.index_cursor_at` is the index position, `official_reports` one row per report with its attempts): **index** (walk from the cursor, dedupe by report id; a page is the last one by what the register sent, not by what the reader kept; a crowd of reports added in one instant is read page by page before the cursor moves a microsecond past it), **link** (company ↔ stock by **LEI** through the stock's `issuer_lei`; origin `Lei`; never an instrument created from the register), **reports** (linked companies first, by Yahoo market cap descending, then the rest by newest report; `ReportsPerRun` 400, `ReportsPerCompany` 6, failed reports wait `FailureBackoff` 2 days and are dropped after `MaxAttempts` 4; a network failure or timeout counts against the report and the phase ends after three in a row, a rate limit or refusal ends it at once; a stock tied after its reports were read gets their notes on the next night). Unlinked companies are sized by revenue, labelled `revenue`, never "market cap". Events **7114–7116** (phase counts, stop code, link counts: ids, counts and codes only). Options: `Market:Esef:{RunTimeBudget,IndexPageSize,ReportsPerRun,ReportsPerCompany,TextReportsPerCompany,MaxReportBytes,FailureBackoff,MaxAttempts}`.

**Measured** (`dotnet run --project tools/Mottainai.MarketTools -- measure-official esef`, eight real reports read from the laptop): 214–861 facts per report, two fiscal years each, 12–17 figures, 0–15 notes, **5–30 s per report; peak working set 140 MiB; temp-folder growth 0 KiB** (nothing touches the disk). At about 15–20 s a report the bootstrap of the register takes **many nights**; the run is resumable and linked companies go first, so what matters reaches the page within the first nights. A bigger `ReportsPerRun` only helps if the budget allows it.

**Report text.** ESEF tags the **notes**, not the management report, so Europe has no "business / risks / outlook" promise. The 16 standard `ifrs-full` text-block concepts are stored as sections with fixed application labels (`EsefNotes`: `activities`, `risk-management`, `segments`, …); the latest two reports of each *linked* company (`TextReportsPerCompany`), caps of 120,000 characters per section, 600,000 per report. `get_filing_sections` serves them like the US text (untrusted `FilingText`, label from `SectionLabel`, never the report's own heading) and says when a report has no tagged note. Budget: text is the one table that can grow; check `pg_total_relation_size('filing_sections')` (the plan's budget is 0.3–1 GB).

**Classification: Wikidata.** `WikidataJob` (`MarketRunKind.Wikidata`, Sundays 05:00 Madrid, lane `wikidata-query` 12 a minute, SPARQL GET by ISIN in batches of 100, at most 60 batches a run, **only European stocks no better source classified**). `wikidata-industry-map.json` (embedded) maps an industry item to a taxonomy key; `InstrumentClassifier.FromWikidata` **votes**: the sector is the majority, a tie goes to the sector that has an item with an industry, then to the key; the **industry is set only when two distinct items agree**. It has the lowest authority (manual, Yahoo, SIC, Wikidata) and a person's correction is never overwritten. Events 7117–7118.

**SEC filers in IFRS.** A 20-F company that reports `ifrs-full` to the SEC (and no US GAAP) is read with the IFRS map instead of waiting for it (`ConceptMap.SecReading` / `ConceptMap.For`).

**`/admin`, tab Company accounts.** **Refresh ESEF accounts** and **Refresh Wikidata** buttons, the ESEF progress line ("index read through …"), and a **per-country table**: stocks, linked, with official years, with four or more, on Yahoo only, and "not on the register" for Germany and Switzerland (country names in the person's language).

**What this changes in the funnel** (results, not rules): European companies with an ESEF history can have up to ten official years in place of Yahoo's four. Proposals for the person (no rule is touched): `MinYears` 5 for companies with official data, a cap on the EPS look-back now that ten years exist, flipping SIC and Wikidata above Yahoo once the chain test supports it, and comparing the `Data` drops before and after the next Monday run.

**Fixtures** are invented (`tests/fixtures/fundamentals/esef/`, the e2e fake register under `/xbrl/` in `e2e/scripts/fake-market.mjs`). Never commit a register response, a company list, a figure or report text.

**Status**: part B implemented and tested locally. ✅ only once, in production, the first nights of `Esef` have run, `/admin` shows the per-country coverage and a linked European stock's page shows ESEF years with their publication date:

```sql
select source, count(*) as companies from official_companies group by 1;
select status, count(*) from official_reports group by 1;
select kind, status, total, ok, failed, error_code from market_refresh_runs where kind in ('Esef','Wikidata') order by created_at desc limit 10;
select pg_size_pretty(pg_total_relation_size('filing_sections')) as text_size;
```
