# Market data sources: step 0 findings (INV-1)

Measured on 2026-12-13 from a developer laptop in Spain, with `tools/Mottainai.MarketTools` (`probe-catalogue`, `probe-xetra`, `coverage`). It is a **local, small-sample** check: the aim was to decide
what can be built, not to have every number. Raw responses stay in `.market-data/` (git-ignored); this page holds aggregates and yes/no results only.

## 1. Trade Republic public catalogue: not decided, probably not usable

What was observed with plain requests (no cookie, no credential, no token; the challenge script was never run):

| Check | Result |
|---|---|
| `https://app.traderepublic.com/robots.txt` and `/sitemap.xml` | Both answer **the app's HTML shell** (200, `text/html`): there is **no robots file** and no sitemap |
| `/browse/stock` | A static single-page app served from S3/CloudFront. The HTML holds **no instrument data** (0 ISIN-like strings); it loads an **AWS WAF challenge script** (`awswaf.com … challenge.js`) |
| How the page gets its data | The bundle opens a **WebSocket** to `api.traderepublic.com` and subscribes to the topic `neonSearch`; its HTTP client attaches `X-aws-waf-token` by default |
| `GET https://api.traderepublic.com/` plain | 400, no WAF header |
| WebSocket handshake, no token, no message | **Accepted** (state Open). Nothing was sent after the handshake |
| Terms of use | **Not read** (they need a person; I found no public page that states a rule on automated access) |
| A bulk file | None. Trade Republic's own MiFIR/systematic-internaliser document says the product range is "on the browse/stock page" |

**What is not known:** whether `neonSearch` answers without a session or token. Finding out means speaking the application's own protocol against its API host, which is the "private API" line of the brief, so I stopped at the handshake.
**Verdict:** there is no static, published catalogue. The data is only reachable through the app's WebSocket protocol, behind a bot-protection layer that the page itself passes by running a challenge. Under the brief ("no circumvention of anti-bot measures") I treat the catalogue as **not viable** unless you rule otherwise after reading their terms.

## 2. Deutsche Börse "All tradable instruments" (Xetra): viable fallback universe

- Public CSV, found on `https://www.xetra.com/xetra-en/instruments/instruments` (the link is `…/resource/blob/<id>/<hash>/data/t7-xetr-allTradableInstruments.csv`; the id and hash change with each publication, so the importer must read the page for the link).
- 2 header lines then a header row (`ISIN`, `Mnemonic`, `Instrument Type`, `Currency`, `MIC Code`…). **5,612 rows** (5,472 distinct ISINs): ETF 3,266 · CS (common stock) 1,745 · ETN 392 · ETC 209. No bonds, no crypto, no indices, no commodities.
- It carries **no popularity or turnover column** here. It does carry the Xetra mnemonics shown in the reference (EUNL, VWCE, SXR8, IS3N, IBE1, ALV, RHM…).

## 3. Coverage per asset type (sample, not popularity-ranked)

Sample: the 20 reference assets plus an even spread through the Xetra list (30 stocks and 30 ETPs). **The spread is not the 200 most popular**, and it includes young or obscure listings, so its rates are a **floor** for the popular
instruments. "Resolves" = a Yahoo symbol through OpenFIGI (or the curated symbol), a quote, and at least one year of daily bars.

| Type | n | Symbol | Quote | ≥ 1 y daily history | Quote + history | Wikipedia (by ISIN or curated id) | Profile (Finnhub / FMP) |
|---|---|---|---|---|---|---|---|
| Stock | 38 | 100 % | 97 % | 92 % | **92 %** | 71 % | **not measured** (no keys set) |
| ETP (ETF/ETC/ETN) | 35 | 100 % | 91 % | 77 % | **77 %** | 0 % | n/a |
| Crypto | 4 | 100 % | 100 % | 100 % | **100 %** | 0 % (curated ids needed) | n/a |
| Index | 2 | 100 % | 100 % | 100 % | **100 %** | 50 % | n/a |
| Commodity | 1 | 100 % | 100 % | 100 % | **100 %** | 100 % (curated id) | n/a |
| Cash account, bonds | not in any source | | | | | | |

- **All 20 reference assets** resolve to a symbol, a quote and more than a year of daily bars (the reference crypto, index and commodity through curated symbols: `BTC-EUR`, `^GDAXI`, `^NDX`, `GC=F`…).
- **Why ETPs are below 90 %:** of 8 failures, 4 are listings under one year old (a real gap in a Xetra spread, not for popular ETFs) and 4 are **wrong listing picks**: OpenFIGI offered a venue whose Yahoo symbol does not exist (`.SW`, `.PA`, one Xetra ticker). The fix is in the design, not in the sources: try the next listing when a symbol is "not found" and remember the one that worked.
- **Wikipedia:** stocks resolve through the Wikidata ISIN property; ETFs essentially never have an ISIN-linked page; crypto ISINs (`XF000…`) are not in Wikidata. Both need the **curated Wikidata ids** of the seed (or the block says "Sin datos").
- **Profiles were not measured.** The Finnhub key is now in user-secrets and in Key Vault (`Market--Finnhub--ApiKey`), but `finnhub.io` was **unreachable from the development laptop** on the day of the check (connection timeout at 188.114.96.x/97.x, while other Cloudflare sites and every other source answered): a network block on that connection, not the key or the client. Measure it again from another network or from Azure. No FMP key is set.
- **The 90 % rule** on the real popularity order needs a catalogue with popularity. On this evidence **stocks, crypto, indices and commodities pass; ETPs are borderline** and should pass once listing fallback exists and young ETFs are out of the top 200.

## 4. Behaviour of the sources (what the design must respect)

- **Yahoo daily history: never `range=max`.** With `range=max&interval=1d` Yahoo silently answers **monthly or quarterly bars** (`dataGranularity: 1mo/3mo`). The request must be `period1=0&period2=<now>&interval=1d` (what yfinance sends). The client does that, and the parser **refuses any history whose granularity is not `1d`**.
- **Yahoo quotes need cookie + crumb** and worked from a Spanish IP: no consent wall. The history endpoint needs neither.
- **Yahoo throttles by IP**: after roughly 400 calls in a few minutes the laptop got `429 Too Many Requests` for a long while (a real browser session was not affected). In production the pace stays at the configured 60 calls a minute, EOD work is batched (50 symbols per quote call), and history is on demand, so this is far below that.
- **Each source runs in its own lane** with its own rate limiter, so a 429 from one never delays another (the coverage tool now runs OpenFIGI → Yahoo, Wikipedia and the profile sources side by side). A refused call is recorded as "not measured", never as "no".
- **Wikimedia** answers 429 now and then to a generic user agent; the client backs off and retries. In production a user agent with a contact URL of the project (not a person) is advisable.
- **OpenFIGI** works without a key at 10 ISINs per call and about 20 calls a minute: enough for the weekly catalogue (23k ISINs ≈ 2,300 calls ≈ 2 hours). A free key raises it tenfold.
- **Xetra CSV** is plain HTTP with a browser-like agent; the link changes with each publication.

## 5. Explorer ticker rule

The reference mixes US tickers with Xetra mnemonics. The rule **"Xetra mnemonic (from the CSV) for European instruments, the US ticker (OpenFIGI) for US stocks, `<symbol> Index` for indices, the symbol for crypto"** reproduced all 13 stock and ETF reference rows that can be derived from data (AAPL, NVDA, MSFT, MU, NOW, ALV, RHM, IBE1, EUNL, VWCE, SXR8, IS3N, JEDI). Indices (`DAX Index`, `NDX Index`) and crypto symbols come from the curated seed, not from data.

## 6. What the fallback cannot deliver

If Trade Republic is not used, these acceptance items are **unattainable** and need your decision:

- The catalogue size (22,950) and the sum of the type counts: the fallback universe is Xetra's 5,612 rows plus the seed.
- **Popularity order.** Xetra has none. A proxy (index membership from the seed, or alphabetical order) is not the reference order, so the first-20 list of acceptance A cannot match.
- **Derivative chips** (Knock-Outs, Warrants, Certificados Factor) and the "Con derivados" filter: not in Xetra's CSV.
- **Spanish TR sector and subtitle texts** ("Energía y agua", "Ordenadores y Redes", "Seguros"…) and the "Subyacente" type: replaced by Finnhub industries through a Spanish label map, and not exact.
- **Cash account** ("Cuenta remunerada") and **crypto** exist only in the curated seed.
- **"Abrir en Trade Republic ↗"**: the URL form of an instrument page is not verified.

## 7. Decisions needed

1. **Catalogue source.** (a) Fallback: Xetra CSV + curated seed + a stated popularity proxy, with the unattainable items above accepted; or (b) you read Trade Republic's terms and rule on whether reading `neonSearch` counts as public-page data (I would then build only that, with no token forging and no credentials).
2. **ETPs below 90 %.** Keep them in the full asset page with listing fallback, or list them with "Sin precio disponible" where history is under a year?
3. **Finnhub key:** done (user-secrets and Key Vault). Profile coverage stays unmeasured until Finnhub is reachable; "Datos clave" falls back to catalogue/seed text if it is not. Whatever the reason a source is down, the page shows the last stored data with its date.

## 8. Wider universe: what else was looked at (2026-12-14)

The Xetra file misses what Trade Republic offers on foreign exchanges (Japan Tobacco, `JP3726800000`). Counts below are from one day's files; nothing third-party is copied here.

| Source | Finding | Decision |
|---|---|---|
| **Börse Frankfurt "All tradable instruments"** (`t7-xfra-BF-allTradableInstruments.csv`, linked from the cash-market page `…/Tradable-Instruments-Xetra/boersefrankfurt`) | Public, daily, 44 MB, the Xetra layout plus `Primary Market MIC Code`. 56k rows, of which 18,290 active stocks and ETPs (14,625 stocks, 3,091 ETFs, 370 ETNs, 204 ETCs); the rest are bonds, funds and warrants. **12,943 ISINs are not on Xetra**. Stocks by home market: NYSE 1,591, ASX 1,019, Hong Kong 926, TSX Venture 925, London 862, Nasdaq 836, Tokyo 751. Lists Japan Tobacco; it also lists SpaceX, which Xetra does too. A read through the application's own client takes seconds and about 100 MiB | **Adopted** (section 9a of market-data.md) |
| financialdata.net (and its `fdnpy` client) | Key needed; the free plan is 300 requests a day. The free international symbol list has **no ISIN** (symbol and name only); ISIN lookup needs the paid plan; its terms could not be read | Not adopted |
| L&S Exchange pre-trade CSV | ISIN, bid and ask only (no name, no type); snapshots depend on the time and the day; downloads are for personal, private, non-commercial use | Not adopted. At most a later "tradable at Trade Republic's main venue" flag |
| EODHD free, gettex, GLEIF, Tradegate | 20 calls a day with partial ISINs / private use only / ISIN-to-LEI pairs only / no public list found | Not adopted |
| Trade Republic's own catalogue | Unchanged from section 1: the app's WebSocket behind a bot-protection layer; no public file | Still not used |

Two things the foreign shares need that the file does not give: the price (OpenFIGI lists the Tokyo line as exchange `JT`; Yahoo wants `2914.T`) and a readable name where the exchange abbreviates (the seed's `names`).

## 9. Fundamentals for the whole catalogue: step 0 findings (INV-4)

Measured on 2026-12-14 from a developer laptop in Spain with `tools/Mottainai.MarketTools` (`probe-fundamentals catalogue | lei | endpoints | variants | coverage | …`). Raw answers stay in `.market-data/` (git-ignored); this page holds aggregates and yes/no results only, never a symbol list, a company list or a figure. A call a source refused is "not measured", never "no". The draw is seeded (`Sampling.Seed`), so a sample can be drawn again.

**Status of this section:** the catalogue, OpenFIGI and GLEIF parts below are measured. The Yahoo parts (variants, coverage, German line, official contrast, industry map, pace) were **waiting for Yahoo to stop answering 429 to the laptop** when this was written and are listed under "Not measured yet".

### 9.1 The catalogue by home market (census, 14,625 common stocks)

Börse Frankfurt states a home market (`Primary Market MIC Code`) for **every** one of the 14,625 common stocks (0 guessed from the ISIN prefix, 0 unknown); 1,745 of them are also in Xetra's file. The table groups the MICs the application will map. A group is a reporting convenience, not a region:

| Group | Stocks | | Group | Stocks |
|---|---|---|---|---|
| Nasdaq | 1,752 | | Toronto | 686 |
| NYSE | 1,693 | | US over-the-counter | 608 |
| TSX Venture, CSE and NEO (Canada, junior) | 1,520 | | Other Europe (AT, BE, PT, IE, GR, PL, CZ, HU, Euronext Growth) | 589 |
| Other (Asia, Africa, Latin America, the Middle East, unmapped) | 1,289 | | France | 399 |
| Nordics (including the Spotlight and First North segments) | 1,093 | | Italy | 222 |
| Sydney | 1,019 | | Switzerland | 201 |
| UK (including AIM) | 936 | | Spain (including BME Growth) | 130 |
| Hong Kong | 926 | | Netherlands | 88 |
| Tokyo | 751 | | Singapore | 30 |
| Germany | 693 | | | |

- **A first version of the table left 3,274 stocks in "Other"**: US over-the-counter segments, Canadian junior exchanges, UK AIM, BME Growth, Euronext Growth and the Nordic growth segments were not mapped. The table above is after adding them. **77 MICs (1,000 stocks) are still unmapped** (largest: two Frankfurt segments, Indonesia, South Africa, a few German regional venues): none is in the US or in the main European markets.
- **Germany (693) and Switzerland (201)** are the stocks that official bulk data will not reach until ESAP (July 2027): the Yahoo-dependent part of a US + Europe ranking is of this size before any market-cap filter.

### 9.2 Home listing in OpenFIGI (sample of up to 70 per group, 1,290 stocks)

OpenFIGI has a listing on the **home exchange** for 99 to 100 % of the stocks of every mapped group (NYSE, Nasdaq, Germany, France, Spain, UK, Switzerland, Netherlands, Italy, Nordics, Tokyo, Hong Kong, Sydney, Toronto, Singapore, US OTC); 97 % for Canadian junior exchanges and 90 % for other Europe. So **MIC → OpenFIGI exchange code → Yahoo suffix** is a workable way to find the home symbol. What looked like a gap in Nordics (23 %) was the growth segments, whose listings OpenFIGI codes differently (`SF`, `FF`, `DF`); a MIC table must carry **more than one exchange code per market**.

**Security types.** Of the home listings in the sample, 80 % are common stock; **ADR 101, Singapore depositary receipt 23, Canadian depositary receipt 10, CDI 5, GDR 3, Dutch certificate 4, closed-end fund 7, REIT 23** and 79 with no home listing. Depositary receipts and funds must be excluded from a ranking universe by security type, and the **region must not follow the home market blindly for a receipt**: the ADR of a foreign company has the US as home market.

### 9.3 Issuer identifiers: GLEIF's ISIN-LEI file against the whole catalogue

One weekly file (9,596,285 pairs, read in a few seconds with 119 MiB peak working set). Share of the **census** of common stocks with a LEI:

| Group | With a LEI | | Group | With a LEI |
|---|---|---|---|---|
| France | 100 % | | Nordics | 85 % |
| Spain | 99 % | | NYSE | 83 % |
| Switzerland | 98 % | | Germany | 75 % |
| Italy | 98 % | | Nasdaq | 74 % |
| UK | 96 % | | Tokyo | 65 % |
| Other Europe | 95 % | | US over-the-counter | 60 % |
| Netherlands | 93 % | | Hong Kong 25 %, Sydney 12 %, Toronto 1 %, TSX Venture and CSE 1 % | |

Overall **8,397 of 14,625 (57 %)**. **580 LEIs are shared by two or more catalogue ISINs** (share classes and dual lines), so grouping is worth doing. Europe is well covered; the US is not complete (a US company's grouping will also need the SEC's own identifier, the CIK); Asia-Pacific and Canada are poor.

**Depositary-receipt trap.** In a seeded draw of 30 US ISINs whose catalogue name says ADR, ADS, GDR or SPON, 16 have a LEI in the file and **none maps to a bank-like entity or to a LEI carrying more than 100 ISINs**: the receipts that have a LEI carry the issuer's own. The sample is small and 14 of 30 have no LEI at all; receipts are excluded from the universe by security type anyway, so grouping does not depend on this.

### 9.4 Yahoo's endpoints (10 symbols, one per kind of market)

- **The fundamentals time series needs no cookie and no crumb** (`ws/fundamentals-timeseries`, HTTP 200 for all 10); `quoteSummary` needs the crumb (401 without it); with the crumb the time series also answers.
- **At most 4 annual years come back** for every figure. A gate of "4 years or more" therefore has no margin: a single missing year fails a company.
- **Four types answer with an empty entry (no data, no timestamps) on all 10 symbols**: `annualTotalRevenue`, `annualEBITDA`, `annualDilutedEPS` and `annualDilutedAverageShares`. Net income, operating income, operating cash flow, capex, free cash flow, total assets, equity, debt, cash and dividends paid do come back with 4 years. **Revenue and diluted shares, two of the core seven, are not available from this endpoint** on any market tested.
- All six `quoteSummary` modules tried (`assetProfile`, `financialData`, `defaultKeyStatistics`, `price`, `summaryDetail`, `calendarEvents`) have content for all 10 symbols, with sector and industry present for all 10; `financialCurrency` differs from the price currency for 4 of the 10 (Hong Kong: CNY accounts, HKD price; Sydney and Toronto: USD accounts; and so on), so the accounts' currency must be stored apart from the trading currency.
- **`TotalDebt` includes lease obligations** (7 of 7 symbols that report both parts).
- Trailing types answered for 8 of 20 figures on the one symbol tried.
- **Pace**: the 25 calls of this part, at 20 a minute, were followed by `429 Too Many Requests` for a long time (an ad-hoc burst of 5 further calls made it worse). INV-1 saw the same after about 400 calls. The laptop's tolerated rate is not established.

### 9.5 Not measured, and what the build does about it

Yahoo answered `429` to the laptop from the 25th call of the endpoints part, for more than an hour afterwards (no `Retry-After`). **Stage A was closed without the Yahoo-dependent parts**, by decision of the owner. They stay available in the tool (`probe-fundamentals variants | coverage | german-line | official | taxonomy | pace`, resumable from the cache) and can be run from another network or when the throttle clears:

| Not measured | What the build does instead |
|---|---|
| Where revenue and diluted shares live (`variants`) | Every figure is nullable; the page and the tools say "Sin datos" for what Yahoo does not give. Nothing derives revenue from other figures |
| Coverage per home market and the 70 % gate (`coverage`) | `/admin` shows, per region, market and source, the stocks in the universe and how many have 4 or more years of each figure, so the gate is read in production instead of guessed. Which figures a ranking may require is decided in INV-6 from that table |
| German line against the home line (`german-line`) | The asset page uses the home line, as agreed; the German line stays the fallback when no home symbol answers |
| Yahoo against SEC and ESEF (`official`) | Both sources write the same tables with a `source` column; the official one wins where both exist, and `/admin` can compare them once INV-5 loads the official data |
| The Yahoo industry map on the 50 labels (`taxonomy`) | The map ships as a **draft written from Yahoo's published list of industry labels, unmeasured**, with its origin shown on every classification and a manual override. It is measured with `probe-fundamentals taxonomy` before anything depends on it |
| The pace Yahoo tolerates (`pace`) | The fundamentals lane is paced low (a few calls a minute), refreshes a stock after its earnings date moves instead of weekly, and the universe it carries is small (Germany and Switzerland and the call-based regions, after the market-cap filter) |

### 9.6 What step 0 changes in the design

- **Source split** (agreed): official bulk data for the US (SEC) and Europe (ESEF) in INV-5; Yahoo only for Germany, Switzerland and the regions the bulk sources do not reach. The "En el foco" ranking covers US and Europe.
- **A MIC table with several exchange codes per market** and the security type from OpenFIGI (depositary receipts, funds and REITs are not stocks to rank; a receipt's region is not its home market's).
- **Issuer grouping by LEI** works in Europe (93 to 100 %) and partly in the US (74 to 83 %): the US needs the SEC's CIK too.
- **Fundamentals tables keep the accounts' currency apart from the trading currency** and one column per figure, nullable, with the source of each row.
- **What was built** ([market-data.md section 13](market-data.md)): the MIC table, security-type filter, LEI grouping (GLEIF file, weekly), versioned never-overwritten accounts per source, the Yahoo lane and the nightly run. **Still to measure once Yahoo answers again from a machine that is not throttled** (the run of 2026-12-14 was limited by a 429 that lasted over an hour): coverage by market against the 70 % gate, Yahoo's German line against the home line, Yahoo against SEC and ESEF, the accuracy of the Yahoo industry map against the 50 labelled companies, and the pace. Until then the map is a draft, the accounts block shows what there is, and `/admin` coverage per region is the instrument that says where Yahoo falls short.
