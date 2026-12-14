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
