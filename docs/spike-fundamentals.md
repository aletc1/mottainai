# Company fundamentals for the US and Europe: spike findings (INV-3)

Measured on 2026-12-13 from a developer laptop in Spain with `tools/Mottainai.MarketTools` (`probe-sec`, `probe-gleif`, `probe-esef`, `probe-taxonomy`, `probe-sections`). It replaces assumptions with
numbers so INV-4 (US), INV-5 (Europe), INV-6 (funnel) and INV-7 (checks) are built on facts. Nothing in `src/` changed: the code is a local, manual tool and is not run in CI.

**How to read it.** Raw responses stay in `.market-data/` (git-ignored); this page holds aggregates, yes/no results and decisions. Every result says which sample it comes from. A result from a
sample says it is one; a census says so. A source that did not answer is "not measured", never "no". Timings are from a laptop on a home connection, **not** from the Container App: they size
the work, they do not promise it. Token counts are **estimates** (characters / 4 for English, / 3.5 otherwise); no model was called. Drafts of the mapping files are in
[fundamentals-drafts/](fundamentals-drafts/) and the synthetic fixtures in `tests/fixtures/fundamentals/`.

**Not measured, and why**

| What | Why |
|---|---|
| Finnhub's industry label (Q11) | `finnhub.io` did not answer a plain request within 15 s from this network (as in INV-1). Measure it from another network or from Azure; until then its place in the order of sources is provisional |
| The CNMV as a Spanish fallback (Q6) | Not needed: Spain is covered by filings.xbrl.org (section 6). Only its `robots.txt` (HTTP 200) and home page (a redirect with no body) were fetched; its terms were not read |
| The terms of use of filings.xbrl.org and of the German Unternehmensregister | Need a person to read them. A search found no official bulk-access terms for the Unternehmensregister, and I did not test it |
| Everything on a Container App | Laptop only; sizes (disk, memory, bytes) transfer, times do not |

## Contents

1. [US: the bulk source (Q1)](#1-us-the-bulk-source-q1)
2. [US: the concept map (Q2)](#2-us-the-concept-map-q2)
3. [US: point in time (Q3)](#3-us-point-in-time-q3)
4. [US: industry (Q4)](#4-us-industry-q4)
5. [US: which listings are stocks, and the link to the explorer (Q5)](#5-us-which-listings-are-stocks-and-the-link-to-the-explorer-q5)
6. [Europe: coverage of filings.xbrl.org (Q6)](#6-europe-coverage-of-filingsxbrlorg-q6)
7. [Europe: the IFRS concept map (Q7)](#7-europe-the-ifrs-concept-map-q7)
8. [Europe: identifiers (Q8)](#8-europe-identifiers-q8)
9. [Europe: publication date (Q9)](#9-europe-publication-date-q9)
10. [Common: the quality metric (Q10)](#10-common-the-quality-metric-q10)
11. [Common: taxonomy (Q11)](#11-common-taxonomy-q11)
12. [Common: annual-report extracts for Claude (Q12)](#12-common-annual-report-extracts-for-claude-q12)
13. [Common: the universe of the funnel (Q13)](#13-common-the-universe-of-the-funnel-q13)
14. [Common: refresh cadence and size (Q14)](#14-common-refresh-cadence-and-size-q14)
15. [Decisions to approve](#15-decisions-to-approve)

---

## 1. US: the bulk source (Q1)

**Method.** The same concept map ([us-gaap-concepts.json](fundamentals-drafts/us-gaap-concepts.json): 18 figures, 51 candidate concepts) was fetched three ways with SEC fair access (a `User-Agent` with a
contact, 8 requests a second, under the 10 the SEC allows). **Sample:** the universe is a census: 5,042 operating registrants listed on Nasdaq, NYSE or CBOE with a 10-K, 20-F or 40-F in the last 18 months
(section 5). The per-company call was measured on a seeded draw of 200 of them.

| | `frames` | `companyfacts` per company | nightly `companyfacts.zip` |
|---|---|---|---|
| Calls | 250 (each candidate concept x 5 calendar periods; 16 had no data) | 5,042 (200 measured: 199 answered, 1 had no XBRL facts) | 1 (+1 `HEAD`) |
| Bytes | 79 MiB | 358 MiB for 199 (1.8 MiB each) → about **8.8 GiB** for the universe | **1.33 GiB** compressed, 18.3 GiB unpacked, 21,013 entries |
| Time (laptop) | 54 s wall time at 8 a second | 0.21 s a call; at least 11 min at 8 a second | 26 s to download; **42 s** to read 5,015 company entries from disk |
| Memory / disk | small | small | read from disk one entry at a time: **291 MiB** peak working set (sampled every 50 ms: a floor), largest entry 30.5 MiB. Disk: 1.33 GiB |
| Point in time | **No**: a frame fact is `accn, cik, entityName, loc, start, end, val`, no `filed`, one value per company and period (the latest) | Yes: every fact has `filed` | Yes (same content as the per-company call) |
| Fiscal years | calendar-aligned periods (`CY2023`); other year ends are approximated | exact | exact |

- **`frames` cannot be the source.** It answers "one concept for everyone in one call", but it keeps only the latest value of each period and no filing date: the ranking could never be rebuilt "as it was known".
  It also needs one call per concept and period (250 here, more for every figure added).
- **Container App limits** (`ca-web`: 0.5 vCPU, 1 GiB memory, **2 GiB** of ephemeral storage at 0.5 vCPU, [Microsoft Learn](https://learn.microsoft.com/azure/container-apps/storage-mounts#ephemeral-storage)):
  the zip (1.33 GiB) fits **alone**; it does not fit together with `submissions.zip` (1.48 GiB, used for SIC and the list of forms). So the bootstrap must read them one after the other and delete each, or read
  entries straight from the server (the server accepts `Range` requests). Memory is fine if one entry is parsed at a time (no parallelism).
- **The weekly refresh does not need the zip.** The EDGAR daily index lists who filed what. Companies in the universe that filed a periodic report (10-K, 10-Q, 20-F, 40-F and amendments) in a week:

  | Week (sample weeks of 2026) | Periodic filings | Universe companies to refresh | `companyfacts` calls at 8 a second |
  |---|---|---|---|
  | newest week with an index (30 Nov to 4 Dec) | 114 | 83 | 0.2 min |
  | quiet week (mid July) | 211 | 170 | 0.4 min |
  | peak 10-K week (23 to 27 Feb) | 1,202 | 999 | 2.1 min |
  | peak 10-Q week (4 to 8 May) | 2,049 | 1,613 | 3.4 min (about 2.9 GiB of transfer, streamed and discarded) |

  The daily index of the newest days is published late (days 7 to 11 December answered 403 on the 13th), so a weekly job must look at the 14 days that end a week ago.

**Recommendation (US bulk source).** Bootstrap once from `companyfacts.zip` (sequentially with `submissions.zip`, each deleted after use); then every week read the daily index of the previous
14 days and call `companyfacts` for the CIKs that filed (at most 1,613 calls, 3.4 min). Re-read the whole zip once a quarter as a reconciliation. Never use `frames`.
**Cost:** bootstrap about 3 GiB of download and 2 to 3 minutes of reading; a weekly run 0.2 to 3.4 minutes and under 3 GiB of transfer; nothing is kept on disk between runs.

## 2. US: the concept map (Q2)

**Method.** For each company the facts of every candidate concept are read; a **fiscal year** is a flow of 330 to 400 days or an instant within 45 days of the year end, counted by the **end date and the length
of the period, never by `fy`/`fp`** (they describe the filing). Year 0 is the company's latest annual period; years 1 to 4 are counted backwards. **Sample: the whole funnel-eligible universe, not a sample**:
4,095 operating registrants that are not banks, insurers, other financials or REITs by the draft SIC map and whose entry is in the zip; 3,634 have an annual period and **3,336 have five fiscal years of data**
(the denominator of the five-year column).

| Figure | Latest year | 4 years back | All 5 years (of those with 5 years of data) |
|---|---|---|---|
| Revenue | 89.7 % | 76.2 % | 80.5 % |
| Gross profit | 52.4 % | 43.5 % | 45.2 % |
| Operating income | 92.5 % | 78.3 % | 84.1 % |
| Depreciation and amortisation | 93.3 % | 80.2 % | 85.3 % |
| Net income | 98.9 % | 83.9 % | 91.2 % |
| Diluted EPS | 92.0 % | 75.4 % | 80.0 % |
| Operating cash flow | 98.5 % | 83.3 % | 90.3 % |
| Capex | 85.1 % | 75.6 % | 75.7 % |
| Debt, a total tag | 47.9 % | 42.1 % | 36.9 % |
| Cash | 98.5 % | 88.7 % | 96.3 % |
| Diluted shares | 95.0 % | 80.6 % | 86.5 % |
| Shares outstanding | 80.2 % | 68.8 % | 70.8 % |
| Dividends paid | 30.4 % | 29.0 % | 28.2 % |
| Total assets | 98.6 % | 83.4 % | 90.8 % |
| Equity | 97.8 % | 89.1 % | 97.0 % |
| Interest expense | 63.0 % | 56.1 % | 50.6 % |

**Derived figures** (every component present): EBITDA (operating income + D&A) 87.6 % latest, 79.5 % over five years; free cash flow (operating cash flow - capex) 85.1 % / 75.6 %; net debt (any debt figure and cash)
62.2 % / 49.3 %; net debt over EBITDA (all of the above) 56.2 % / 43.3 %; dilution check (diluted or outstanding shares) 97.3 % / 90.8 %; payout (dividends, operating cash flow, capex) 27.8 % / 25.9 %.

**What the candidates showed (share of companies for which a candidate is the first that covers the latest year):**

- **Revenue**: `RevenueFromContractWithCustomerExcludingAssessedTax` 58.4 %, `Revenues` 24.5 %, `…IncludingAssessedTax` 6.7 %, the pre-2018 `SalesRevenue*` tags 0.1 %; 10.3 % have none (pre-revenue companies and unusual presenters). The order of the draft is right.
- **Depreciation and amortisation**: `DepreciationDepletionAndAmortization` 56.5 % first, `DepreciationAndAmortization` 17.3 %, `DepreciationAmortizationAndAccretionNet` 1.3 %, plain `Depreciation` 18.2 %. A company that reports only `Depreciation` leaves amortisation out of EBITDA: that
  case must be flagged ("depreciation only"), not mixed in silently.
- **Debt has no standard tag**: a combined total exists for 47.9 % (`LongTermDebt` 36.6 % of them), non-current 40.9 %, current 33.7 %. A company with no debt tag may truly have no debt. INV-4 must **sum the components** (non-current + current + short-term borrowings) and decide
  what a missing one means (decision 4).
- **Dividends paid** exist for 30.4 %: absence usually means "none", so a missing value is zero only when the cash-flow statement is present.
- **Capex**: `PaymentsToAcquirePropertyPlantAndEquipment` 73.1 %; the three fallbacks add 12 points; 14.9 % have none.
- **Interest expense**: `InterestExpenseNonoperating` 38.6 % first, `InterestExpense` 18.0 %; 37.0 % have none.

**Traps found (all measured on the 3,634 companies with an annual period, 216,959 anchor periods of revenue, net income and total assets):**

| Trap | Size |
|---|---|
| The same period is stated in several filings (a 10-K repeats the previous years) | 48.0 % of periods |
| The same period with a different value (restated) | 6.8 % of periods; **71.5 % of companies** have at least one |
| `fy` is not the year of the period (it is the filing's) | 62.6 % of annual facts |
| A 10-K carries a quarterly (about 3-month) fact tagged `FY` | 61.5 % of companies |
| Fiscal year does not end in December | 23.7 % |
| 52/53-week years (the year-end date drifts by days) | 9.5 % |
| A figure reported in another unit (CNY, SGD, HKD, CAD, JPY, EUR…) | about 5 % of companies for each figure |
| The company reports IFRS (`ifrs-full`) inside the SEC data (20-F filers) | 7.9 % ifrs-full only, 4.3 % both, 87.1 % us-gaap only, 0.7 % neither |
| An operating registrant with no `companyfacts` entry | 27 of 5,042 (0.5 %) |

**Recommendation (US concept map).** Adopt the draft map with these changes: sum debt components instead of looking for a total; keep plain `Depreciation` as a flagged fallback; keep the unit with every fact and convert with the
ECB rates (the market options keep 9 currencies; CNY, HKD and SGD would have to be added); treat the 7.9 % of IFRS filers in the SEC data with the IFRS map of section 7; always pick the value by period and `filed`, never by `fy`.
**Cost:** one scan of the zip per bootstrap (42 s here); storing the 18 figures for five years is about 90 values a company, under 0.5 million rows for the universe (an estimate from the rule, not measured).

## 3. US: point in time (Q3)

**Confirmed.** Every fact in `companyfacts` carries `filed`: **0 of 7,981,964** facts lacked it (all candidate-concept facts of the 5,015 companies read). A fact also carries `accn` (the filing) and `form`.

**The rule** (`PointInTime.ValueKnownOn`, tested on the fixture `companyfacts-traps.json`): of the facts with the same concept, unit, `start` and `end`, keep those with `filed <= X` and take the latest `filed` (ties: the larger accession number). A restatement
replaces the first value only from its own filing date; before it, the first value is the one that was public.

**Why it matters:** the value known the day after a period's first filing differs from today's value in **6.6 %** of periods (restated periods are 6.8 %). Without the rule, a ranking "as of" a past date would use data that did not exist yet.
`frames` cannot do this (section 1).

**Recommendation.** Store every fact with its `filed` and `accn`, never overwrite on restatement (append), and resolve "as of X" with the rule above. **Cost:** about 1.5x the rows of "latest only" for the periods that have a restatement (48 % of periods are stated twice).

## 4. US: industry (Q4)

**Sample: a census of the 6,021 registrants the SEC lists on Nasdaq, NYSE or CBOE.** `sic` is present for **93.4 %** (5,624) and for **99.1 %** of the 5,359 operating registrants with a recent annual report. The draft SIC map
([sic-map.json](fundamentals-drafts/sic-map.json): four-digit ranges, the narrowest wins) maps all of those but two codes: 8111 (legal services) and 0000 (to add / leave unmapped, and reported).

| Treatment of the 5,359 operating registrants | Count |
|---|---|
| Included in the funnel | 4,119 |
| Excluded as financial | 1,018 |
| Excluded as REIT (SIC 6798) | 171 |
| Unmapped | 2 |

**Recognising the excluded ones.** Banks: SIC 6021, 6022, 6029, 6035, 6036 (329); insurers: SIC 6300 to 6411 (137); REITs: SIC 6798 (171); other financial (61xx, 62xx, 67xx apart from 6798): 562, which includes the
blank-check companies (SIC 6770). A company with a SIC outside these ranges that is a bank in substance would pass (not measured).

**Recommendation.** Use SIC as the first classification source for the US; flag the excluded groups by SIC range as above; keep an override table for what SIC cannot say (see Q11: it has no "internet platform", so search and social media
land in "IT services"). **Cost:** none beyond `submissions.zip`.

## 5. US: which listings are stocks, and the link to the explorer (Q5)

**Sample: a census of the 7,891 tickers the SEC lists on a US exchange (6,021 CIKs).** A ticker's kind is decided from its suffix (`-P*` preferred, `-WT`/`-W*` warrants, `-U` units, `-R` rights), the forms the filer
files (fund forms such as N-CSR, N-PORT, 497), SIC 6221 / 6726 and 6770, and whether it filed an annual report in the last 18 months.

| Kind | Tickers | CIKs |
|---|---|---|
| Operating company with a recent annual report, common listing | 5,897 | **5,042** (10-K 3,928; 20-F 973; 40-F 136; 10-KT 5) |
| Blank check (SPAC) | 726 | 274 |
| Fund or trust | 587 | 511 |
| Preferred, warrant, unit or right (by suffix) | 474 | 238 |
| Operating company without a recent annual report | 207 | 178 |

`entityType` in `submissions` is `operating` for 4,528, `other` for 1,486 and `investment` for 7 CIKs: too coarse alone. 1,057 CIKs have more than one ticker (share classes, preferred, warrants): **fundamentals are per company (CIK), not per class**.

**Linking a CIK to an explorer instrument.** The explorer's stocks (the Xetra common stocks plus the seed's stocks: **1,751**, all resolved by OpenFIGI) were taken to their US ticker and matched to the SEC list:
**1,520** have a US listing; **937 (61.6 %)** link to a CIK through the ticker, 932 of them to a company with a recent annual report. The 583 that do not link are mostly over-the-counter ADRs and lines of foreign companies. The
827 explorer stocks whose ISIN starts with `US` all link (100 %). Tickers differ in spelling (`BRK/B`, `BRK-B`, `BRK.B`): normalise before matching.

**Recommendation.** The universe of US stocks is "operating company with a recent annual report and a common listing" (5,042 CIKs, 4,125 outside the excluded groups). Link CIK to instrument by ISIN → OpenFIGI → ticker → SEC list; keep unlinked companies
as companies without an instrument (decision 7). **Cost:** one OpenFIGI pass (1,751 ISINs in about 9 minutes at its own pace, cached) and the weekly SEC ticker file (519 KB).

## 6. Europe: coverage of filings.xbrl.org (Q6)

**Method.** The whole index was downloaded once (27,839 reports, 7,236 entities of which 4,043 have a LEI, 28 countries; the site is slow, about 40 minutes for 28 pages of 1,000) and joined locally on the LEI. "Last fiscal year" = a report whose period ends between
2025-06-30 and 2026-06-29 (FY2025); FY2024 is the year before. **Samples:** (a) **907 European ISINs of the explorer** (the Xetra common stocks with an EU, EEA, UK or CH ISIN); (b) the **IBEX 35 (34 members found, one short) and the EURO STOXX 50
(50)** built from the component tables of Wikipedia and Wikidata (the seed has no member lists; reviewed by hand, in `.market-data/index-members.json`, not committed).

**(a) The explorer's European stocks**

| Country | ISINs | LEI found | FY2025 | FY2024 | Any report |
|---|---|---|---|---|---|
| DE | 404 | 100.0 % | **0.0 %** | **0.0 %** | 0.5 % |
| FR | 73 | 100.0 % | 67.1 % | 87.7 % | 95.9 % |
| GB | 69 | 98.6 % | 82.6 % | 82.6 % | 87.0 % |
| NL | 59 | 89.8 % | 64.4 % | 74.6 % | 78.0 % |
| CH | 58 | 100.0 % | **0.0 %** | 1.7 % | 5.2 % |
| SE | 37 | 100.0 % | 89.2 % | 89.2 % | 91.9 % |
| AT | 32 | 100.0 % | 87.5 % | 84.4 % | 87.5 % |
| ES | 31 | 100.0 % | 100.0 % | 100.0 % | 100.0 % |
| IT | 31 | 100.0 % | 54.8 % | 77.4 % | 93.5 % |
| DK | 27 | 100.0 % | 92.6 % | 96.3 % | 96.3 % |
| IE | 24 | 62.5 % | 0.0 % | 0.0 % | 0.0 % |
| LU | 22 | 36.4 % | 0.0 % | 18.2 % | 27.3 % |
| BE | 18 | 100.0 % | 50.0 % | 72.2 % | 100.0 % |
| FI | 16 | 56.3 % | 56.3 % | 56.3 % | 56.3 % |
| **All** | **907** | **95.5 %** | **32.6 %** | **36.7 %** | **39.9 %** |

**(b) The indices.** IBEX 35 (34 ISINs): FY2025 **91.2 %**, FY2024 88.2 %, any report 94.1 %. EURO STOXX 50 (50 ISINs): FY2025 **50.0 %**, FY2024 62.0 %, any 68.0 %; by country: DE 0 of 16, FR 66.7 % (any 100 %), NL 87.5 %, ES 4 of 4, IT 25 % (any 100 %), FI 2 of 2, BE 1 of 1.

**Reading it.**
- **Spain is covered** (IBEX 35 91 %, any report 94 %), so **the CNMV fallback is not needed**.
- **Germany and Switzerland are not on the site at all** (DE 0 of 404, CH 3 of 58 with any report): German issuers file their ESEF reports with the Unternehmensregister (what the search results say; not tested), and I understand Switzerland does not mandate ESEF (not checked). This is the gap: 16 of the 50 EURO STOXX 50 stocks and 44 % of the explorer's European stocks.
  The Unternehmensregister serves ESEF files as XHTML with no PDF; I found no official bulk or API terms for them, and did not test it.
- France, Italy, Netherlands and Belgium are low only for FY2025 and high for "any report": the reports arrive late on the site (median 119 days after the period end, p90 300; section 9), so the FY2025 column understates the structural coverage.
- Ireland, Luxembourg and Bulgaria are low because many of those ISINs are not operating issuers that file ESEF through this site, or have no LEI in GLEIF (section 8).
- **ESAP** (the single access point): ESMA must open the platform to the public by **10 July 2027**; data collection from national bodies began in July 2026 and ESEF filers' data is expected from mid-2027; later phases are 10 January 2028 and 10 January 2030
  ([ESMA](https://www.esma.europa.eu/press-news/esma-news/esma-launches-data-collection-under-first-phase-esap), [Consob](https://www.consob.it/en/web/consob/esap-european-single-access-point-en), [XBRL International](https://www.xbrl.org/?p=18869)). I could not confirm from these pages which body will collect ESEF reports.

**Recommendation (Europe source).** filings.xbrl.org for now (JSON:API plus xBRL-JSON), with ESAP as the planned replacement behind the same interface; no Spanish fallback; Germany and Switzerland are shown as "not covered" until ESAP, with coverage per country visible in the app. Whether to chase the Unternehmensregister is a decision for you (decision 2).
**Cost:** the index is 28 calls but slow (use `sort=-date_added` and stop at the last known date for weekly runs); no key.

## 7. Europe: the IFRS concept map (Q7)

**Method.** The latest report whose period ends on or after 2024-06-30 of every sample company with a LEI: **344 reports** (the explorer's European stocks and the index members that have one; all of them, no cap), 330 with a readable annual period, from the xBRL-JSON served by the site
(2.59 GiB, 7.9 MiB each, 1,294 s with four downloads in parallel at 2 requests a second). Only facts with no dimension are read (a dimensional fact is a part, not the total). A report holds the current year and one comparative, so the table has two columns;
five years need three or more reports (see below). Periods follow the xBRL-JSON rule: an instant is written as the day after, a duration's end is exclusive.

| Figure | Latest year | Prior-year comparative |
|---|---|---|
| Revenue | 83.6 % | 80.6 % |
| Gross profit | **37.3 %** | 35.5 % |
| Operating income (`ProfitLossFromOperatingActivities`) | 83.6 % | 80.9 % |
| Depreciation and amortisation | 50.3 % | 48.5 % |
| Net income (`ProfitLoss`) | 100.0 % | 96.7 % |
| Diluted EPS | 90.9 % | 87.9 % |
| Operating cash flow | 98.2 % | 94.8 % |
| Capex | 73.6 % | 70.9 % |
| Debt, `Borrowings` (a total) | **2.4 %** | 2.4 % |
| Non-current borrowings / current borrowings | 62.7 % / 63.0 % | 60.0 % / 60.3 % |
| Cash | 97.9 % | 96.4 % |
| Diluted shares | **14.2 %** | 14.2 % |
| Shares outstanding | **10.3 %** | 10.0 % |
| Dividends paid | 77.6 % | 76.7 % |
| Total assets | 98.2 % | 95.2 % |
| Equity | 97.9 % | 97.9 % |
| Interest expense (`InterestExpense` 19.1 % first, `FinanceCosts` 60.0 % first) | 85.8 % | 83.9 % |

**Derived (latest year):** EBITDA 44.2 %, free cash flow 72.4 %, net debt 65.8 %, net debt over EBITDA inputs 30.9 %, quality A (operating income / total assets) 81.8 %, quality B (operating cash flow / total assets) 96.4 %, quality C (gross profit / total assets) 36.7 %,
dilution check 21.8 %, payout 55.2 %.

**By country (latest year; revenue / operating income / gross profit / operating cash flow / capex / diluted EPS):** FR (66 reports) 87.9 / 83.3 / 19.7 / 98.5 / 40.9 / 98.5; GB (59) 81.4 / 86.4 / 45.8 / 100 / 91.5 / 93.2; NL (44) 88.6 / 84.1 / 45.5 / 100 / 72.7 / 97.7; ES (36) 80.6 / 86.1 / 33.3 / 100 / 86.1 / 83.3;
SE (31) 93.5 / 93.5 / 67.7 / 100 / 90.3 / 96.8; AT (28) 82.1 / 89.3 / 28.6 / 96.4 / 57.1 / 85.7; IT (27) 59.3 / 55.6 / 11.1 / 88.9 / 85.2 / 63.0; BE (14), DK (12) and FI (9) are small samples.

**Gross profit and the income statement.** **62.7 % do not report `GrossProfit`**; 41.2 % use `CostOfSales` (by function), 41.8 % show costs-by-nature markers, and **55.5 % have neither `CostOfSales` nor `GrossProfit`**. France is at 19.7 % gross profit, Italy 11.1 %.

**Own (extension) concepts.** Every report has at least one; **a median 14.2 % of a report's non-dimensional facts use the issuer's own concept**. 16.4 % have no `ifrs-full:ProfitLossFromOperatingActivities`; of those, **81.5 % have an own duration fact whose name looks like an operating result**
(a heuristic on the concept name, not a verified mapping). **Anchoring** (30 report packages stratified by country, 591 MiB; all 30 carry a definition linkbase with `wider-narrower` arcs): **97.6 %** of the 595 extension concepts used in non-dimensional facts are anchored to an
`ifrs-full` concept. But an anchor points to the closest wider concept, usually a subtotal, not the figure: of the reports that lack the standard concept, one in five is reachable through an anchored own concept (revenue 1 of 5, operating income 1 of 6, capex 2 of 8,
operating cash flow 1 of 2, gross profit 0 of 21, net income 0 of 1). So anchoring helps but does not close the gap.

**History per company.** A report holds two years. In the index, of 363 sample companies with a report in the last five years, 66 % have reports for five or more fiscal years and 86 % for four or more.

**Reporting currency** (330 reports): EUR 227, GBP 35, USD 31, SEK 28, DKK 9; 9.1 % have a non-calendar year; 0.9 % are 52/53-week.

**What this means for the draft IFRS map.** The three candidate sets I wrote for debt and shares do not work: `Borrowings` covers 2.4 %; the share counts (`AdjustedWeightedAverageShares`, `WeightedAverageShares`, `NumberOfSharesOutstanding`) are mostly dimensional or in a note,
so the **dilution check (shares not growing more than 2 % a year over three years) cannot be done for most European companies** from non-dimensional facts (21.8 % latest year, before even needing three reports).

**Recommendation (IFRS map).** Same figures as the US; debt as non-current + current borrowings (and a decision on lease liabilities, 44 % report them separately); operating income with a fallback to a derivation (profit before tax + finance costs; **not measured**) and a manual map of own concepts for the
largest issuers; gross profit is **not** a core figure for Europe; for dilution use EPS and net income to derive a share count (not measured) or mark the check "no data". **Cost:** a report is 7.9 MiB, 10 s to fetch: the bootstrap of about 2,400 filers is about 18 GiB of transfer and
about 2.5 hours at the measured rate; the tool needed 1.9 GiB of memory with four reports in memory at a time, so INV-5 must read one report at a time with a streaming reader.

## 8. Europe: identifiers (Q8)

**Method.** The ISIN-LEI relationship file (GLEIF) was read locally and GLEIF's API was called per ISIN, on the same **sample of 917 European stocks** (907 explorer + 10 index members not already there). The API was asked for the 74 ISINs the file did not resolve and for a seeded 200 of the 843 it did
(to compare); Wikidata (ISIN → LEI) was tried on what both left unresolved.

| | Result |
|---|---|
| The file | 32.1 MiB compressed, 311 MiB unpacked, 9,596,295 pairs; downloaded in 2 s, read in 1 s; 176 MiB peak working set. **843 of 917 resolved (91.9 %)** |
| The API per ISIN | 277 calls in 273 s (60 a minute allowed). **0 of the 74** the file missed (it is the same data); **200 of 200 agree** with the file |
| Wikidata (P946 → P1278) | 31 of the 74 resolved |
| Together | **874 of 917 (95.3 %)** |
| Left for manual resolution | **43** (explorer 41, IBEX 35 1, EURO STOXX 50 1): LU 14, IE 9, FI 7, NL 6, BG 4, BE 1, ES 1, GB 1 |

By country the file resolves DE, FR, CH, SE, AT, IT, DK and LI at 97 to 100 %; NL 83 %, ES 90 %, IE 37.5 %, LU 0 %, FI 0 %, BG 0 %. The 66 index members that have a LEI in Wikidata all agree with the file.

**Recommendation.** Use the file weekly as the base (one 32 MiB download, one second), Wikidata for the gaps, and a manual queue (`identifier_issues` in `/admin`) for the rest (4.7 % of this sample). Drop the per-ISIN API except for a single manual lookup: it adds nothing to the file.
**Cost:** 32 MiB a week, seconds of CPU, no key.

## 9. Europe: publication date (Q9)

Three candidates, all measured.

| Field | Where | Findings |
|---|---|---|
| `published` | the filings index | present for **15.0 %** (4,186 of 27,839); where both exist, `date_added` minus `published` is a median 20 days, p90 909 days; `date_added` is earlier than `published` in 10 cases |
| `date_added` | the filings index | always present; the date the site added the report, **not** the date it became public: a bulk re-add in October 2026 touched 934 reports of FY2025. FY2025 European reports: median 119 days after the period end, p10 64, p90 300 |
| `tp:publicationDate` | the report package's `taxonomyPackage.xml` | present in 25 of 30 packages read; set by the issuer's tooling, between 45 and 120 days after the period end in 21 cases, but **before** the period end in 4 (it repeats the taxonomy date); `date_added` minus it: median 14 days, but over a year in 5 cases |

**Recommendation (point-in-time rule for Europe).** "Known on date X" = `published` if present, else `date_added`, both **conservative (late)** and marked as such. Do not use the package date (unreliable). For the live weekly funnel the difference does not matter; it matters for any back-test, which should
add a margin. **Cost:** none (fields already in the index).

## 10. Common: the quality metric (Q10)

**Evidence** (latest year, from sections 2 and 7):

| Metric | US (4,095 companies, funnel-eligible) | Europe (330 reports) |
|---|---|---|
| A: operating income / total assets | 92.5 % (82.4 % over five years) | 81.8 % |
| B: operating cash flow / total assets (the cash-based variant) | 98.5 % (88.5 %) | 96.4 % |
| C: gross profit / total assets (Novy-Marx) | 52.4 % (44.0 %) | 36.7 % |

C is out: it does not exist for 63 % of IFRS reporters and 48 % of US ones. B has the best coverage in both, but it is operating cash flow over assets, not the literature's cash-based operating profitability (which subtracts accruals), and it moves with working capital and with
where a company classifies interest and tax. A is the closest to the evidence the design cites and the coverage is acceptable. **IFRS 18** (effective for periods beginning on or after 1 January 2027, earlier application allowed) makes an "operating profit" subtotal mandatory and defines it
([IFRS Foundation](https://www.ifrs.org/issued-standards/list-of-standards/ifrs-18-presentation-and-disclosure-in-financial-statements.html), [ESMA statement](https://www.esma.europa.eu/sites/default/files/2026-02/ESMA32-193237008-9180_Public_Statement_IFRS_18.pdf)): European coverage of A should rise from
FY2027 reports, but the definition changes with it, so the series has a break to be marked.

**Recommendation (quality metric).** **A: operating income / total assets**, in percentile within the sector, with "no data" (not a substitute) when operating income is missing; B only as an informational line on the page. **Cost:** about 8 % of US and 18 % of European companies drop out of stage 3 until
the own-concept mapping (decision 4) and IFRS 18 close the gap.

## 11. Common: taxonomy (Q11)

**The draft** ([taxonomy.json](fundamentals-drafts/taxonomy.json)): **11 sectors and 63 industries** with Spanish and English names and the funnel treatment of each (banks, insurers, other financials and REITs excluded), plus the maps
([SIC](fundamentals-drafts/sic-map.json), [Finnhub's labels](fundamentals-drafts/finnhub-industry-map.json), [Wikidata's industry items](fundamentals-drafts/wikidata-industry-map.json), 113 items). The SIC and Finnhub maps were written **before** the measurement; the Wikidata map was
written from the labels of the explorer's stocks **with the 50 test companies left out**, reading the label text (not from memory of identifiers).

**The test.** **50 well-known companies, 25 US and 25 European**, chosen to spread over the 11 sectors, labelled by hand with a sector and an industry of the draft taxonomy. The labels come from **my knowledge of each company's own public description of its business**
(10-K Item 1 or the annual report's business model); **I did not re-read those filings for this spike**, and the labels were written before any source was queried. The ISINs and the label file stay in `.market-data/labels.json`; the labels are listed below.

| Region | Company, label (sector / industry) |
|---|---|
| US | Apple (technology / hardware), Microsoft (technology / software), NVIDIA (technology / semiconductors), Amazon (consumer discretionary / internet retail), Alphabet (communication / internet platforms), Meta Platforms (communication / internet platforms), Tesla (consumer discretionary / automobiles), JPMorgan Chase (financials / banks), Visa (financials / consumer finance and payments), Johnson & Johnson (health / pharmaceuticals), Eli Lilly (health / pharmaceuticals), Exxon Mobil (energy / integrated oil and gas), Coca-Cola (staples / beverages), Procter & Gamble (staples / household and personal products), Walmart (staples / food and drug retail), Home Depot (discretionary / retail), Boeing (industrials / aerospace and defense), Caterpillar (industrials / machinery), Verizon (communication / telecom), Netflix (communication / media and entertainment), NextEra Energy (utilities / electric), Newmont (materials / metals and mining), Union Pacific (industrials / road, rail and marine), Prologis (real estate / REITs), McDonald's (discretionary / hotels, restaurants and leisure) |
| Europe | Iberdrola (utilities / electric), Inditex (discretionary / retail), Banco Santander (financials / banks), Telefónica (communication / telecom), Repsol (energy / integrated), Amadeus IT Group (technology / IT services), Ferrovial (industrials / construction and engineering), Cellnex (communication / telecom), SAP (technology / software), Siemens (industrials / conglomerates), Allianz (financials / insurance), Mercedes-Benz Group (discretionary / automobiles), Deutsche Telekom (communication / telecom), BASF (materials / chemicals), Bayer (health / pharmaceuticals), ASML (technology / semiconductor equipment), LVMH (discretionary / apparel and luxury), TotalEnergies (energy / integrated), Sanofi (health / pharmaceuticals), Air Liquide (materials / chemicals), Airbus (industrials / aerospace and defense), Nestlé (staples / food), Novartis (health / pharmaceuticals), Unilever (staples / household and personal products), Anheuser-Busch InBev (staples / beverages) |

**Result (n = 50; "of all" counts a source that did not answer as wrong):**

| Source | Answered | Sector right (of all) | Industry right (of all) | Industry right (of those that gave one) |
|---|---|---|---|---|
| SIC (US only, n = 25) | 100 % of US | **84 %** | 80 % | 80 % |
| Finnhub | **not measured** (unreachable from here) | | | |
| Wikidata P452 (n = 50) | 88 % | **74 %** (US 68 %, Europe 80 %) | 42 % (US 44 %, Europe 40 %) | 62 % |
| Chain SIC → Finnhub → Wikidata (n = 50) | 94 % | **82 %** (US 84 %, Europe 80 %) | 60 % (US 80 %, Europe 40 %) | 70 % |

Wrong at sector level in the chain: Alphabet and Meta (SIC 7370 puts them in technology; the label says internet platform, which SIC has no code for), Visa (SIC maps it to business services), Walmart (Wikidata says "retail", which the map sent to discretionary),
Bayer and Novartis (a Wikidata industry item that the map sent to materials). Wikidata often gives several industries for one company; the map takes the first mapped one, which is arbitrary. Of the 50, Wikidata knew 49 ISINs, all with an industry; 44 of those items were in the map.

**Limits.** 50 companies, all well known, labelled by one person who also wrote the maps: the figures are indicative and probably flatter the sources. The labels of the same companies were not used to write the SIC or Wikidata maps. Finnhub is unmeasured.

**Recommendation (order of the classification sources).** **US: SIC first** (84 % sector, 80 % industry, no cost), with a small override table for what SIC cannot express (internet platforms); **Europe: Wikidata for the sector** (80 %), the **industry only when it is confirmed**
(a second source agrees, or a person set it in `/admin`), because 40 % is too low to show as fact; **Finnhub third, provisional** until it is measured from Azure (put it second in Europe if it turns out to be reachable and good); manual correction last. The page shows the origin of each classification. Revise the Wikidata map to take the
most specific item and to vote across several. **Cost:** none (SIC is in `submissions`; Wikidata queries are cached and weekly).

## 12. Common: annual-report extracts for Claude (Q12)

**US 10-K.** **Sample: 30 10-Ks drawn (seeded) from the 4,218 US-listed registrants whose latest annual report is a 10-K.** The text is cut at the "Item" lines of the text (Items 1, 1A, 7), choosing for each item the occurrence followed by the longest stretch (the table of contents lists them too).

| | Result |
|---|---|
| Item 1, 1A and 7 all found and of at least 3,000 characters | **30 of 30**; in document order 29 of 30 |
| Whole 10-K | median 105,000 estimated tokens, p90 143,000 |
| Item 1 (business) | median 12,700 tokens, p90 30,100, max 63,500 |
| Item 1A (risk factors) | median 18,700, p90 61,200, max 74,600 |
| Item 7 (MD&A) | median 13,300, p90 23,500, max 23,800 |
| Stored text of the three sections | 223 KiB a filing as text, **63 KiB** gzipped |

A spot check of ten filings (headings and lengths) showed real section starts in different spellings ("Item 1. Business.", "ITEM 1A - Risk Factors"). Smaller reporting companies may write "not required" under 1A: all 30 sampled had a real section, so that case was not exercised.

**ESEF report.** **Sample: 20 reports, stratified by country (seeded)** from the 344 of section 7. A report is the **full annual report in the issuer's language**: median 263,000 estimated tokens (p90 601,000). Cutting by heading elements and multilingual keywords **does not work**: only
**3 of 20** reports have five or more heading elements (the rest were typeset from a design tool or a PDF and are plain styled paragraphs); business, risks and outlook were each found in those 3 only, and the outlook never reached a plausible length; **0 of 20** gave all three. What is
structured is the **notes to the financial statements**, tagged as text blocks in the xBRL-JSON: in the 344 reports, 90 % carry the financial risk management note, 90 % the reportable segments, 88 % the earnings per share note; but the **management report (business model, outlook) is not tagged**,
and the text blocks are HTML with tables (a report's text blocks together are about 1.4 million estimated tokens, markup included).

**Recommendation (extracts).** **US:** cut 10-Ks by Item (30 of 30), store three text sections per filing with their heading, plus the filing's accession and date; about 223 KiB a filing as text (4,218 filings: about 0.9 GB raw, about 0.27 GB gzipped; PostgreSQL compresses large text itself), the latest two filings per company. **Europe:** do not promise
business, risks and outlook in INV-5; store the report as ordered **chunks of about 2,000 tokens** with the nearest heading when there is one, serve the **tagged notes** as named sections (financial risk management, segments), and let `get_filing_sections` search the chunks by words for the rest; the whole report is about 0.9 MB of text, so
1,000 to 2,400 reports are about 1 to 2 GB raw before compression (an estimate). **Cost:** the US cut is a regular expression and 0.1 s a filing; the European text needs the HTML of the report (about 8 MiB) on top of the JSON.

## 13. Common: the universe of the funnel (Q13)

**US (a census).** 5,042 operating companies with a recent annual report and a common listing (4,125 outside the excluded financial and REIT groups). The explorer has **928** of them (1,751 explorer stocks, 1,520 with a US listing, 937 linked to a CIK). **4,114 (81.6 %) are missing from the explorer**
(Nasdaq 2,638, NYSE 1,475, CBOE 1). In a seeded draw of 50 of the missing ones, **50 of 50** have a Yahoo quote under their SEC ticker (the SEC ticker is a valid Yahoo symbol), so a price is not the obstacle.

**Europe.** 2,399 issuers in a European country filed a report for FY2025 on the site; **297 match an explorer or index stock** and **2,102 do not** (GB 475, SE 312, DK 266, NO 201, FR 133, FI 115, GR 108, IT 90, ES 82, NL 65, MT 54, AT 45); 1,696 of the missing have at least one ISIN in GLEIF's file.
In a seeded draw of 50 of those: 42 (84 %) have a listed share by OpenFIGI, 42 a Yahoo symbol and **31 a Yahoo quote**; extrapolated, about **1,300** of the 2,102 could be added with a price (a sample of 50: wide margin). Many of the 2,102 are issuers of listed bonds only, which have an ISIN but no share.

**The explorer's stocks with fundamentals:** about 928 US + 297 European of 1,751 (70 %); Germany is the hole (404 of the explorer's 917 European ISINs, none covered).

**Recommendation (universe).** **Do not add thousands of instruments.** Keep fundamentals by company (CIK, LEI), independent of the explorer, and link to an instrument when one exists. Add a company as an instrument (with a symbol) when it passes stage 3 of the funnel (candidates: 200 to 400 a region per the design, so at most about 800)
or when someone opens it; the numbers above say the cap if all were added: about 4,100 US and about 1,300 European. **Cost:** a few hundred symbol lookups at OpenFIGI's pace; nothing for the rest.

## 14. Common: refresh cadence and size (Q14)

**US.** Weekly job: the daily index of the 14 days ending a week ago, then `companyfacts` for the companies that filed: 83 calls in a quiet week up to **1,613 in the peak 10-Q week** (3.4 min, under 3 GiB streamed). A quarterly full read of the zip (42 s here) reconciles. Annual reports (10-K, 20-F, 40-F) cluster in **February and March: 4,205 of the
6,157 filed in the last 12 months (68 %)**, with April 684 and a trickle the rest of the year. Storage: the facts of 18 figures for 5 years; yearly growth about 18 x 4,100 annual values plus restatements (under 0.2 million rows, an estimate), plus 223 KiB of extract text per new 10-K (about 0.9 GB a year raw, 0.27 GB gzipped).

**Europe.** Weekly: poll the index for reports added since the last run (a median **35 a week**, p90 179; a bulk re-add can make 1,000 or more), fetch the xBRL-JSON of each (7.9 MiB, about 10 s: a median week is minutes). FY2025 reports of European countries were added mainly in **March (416), April (594), May (233) and June (132)**, with a bulk re-add in October (934). Bootstrap of about 2,400
filers: about 18 GiB and about 2.5 hours. GLEIF: one 32 MiB file a week. Storage per report: the figures (small) plus the text chunks (about 0.9 MB raw).

**Memory.** US: parse one `companyfacts` entry at a time (largest 30.5 MiB; 291 MiB peak working set measured). Europe: the tool peaked at 1.9 GiB with four reports in memory: INV-5 must read one report at a time with a streaming reader.

## 15. Decisions to approve

| # | Decision | Numbers next to it | Recommendation |
|---|---|---|---|
| 1 | **US bulk source** | zip 1.33 GiB / 42 s read / 291 MiB peak; per company 8.8 GiB / 5,042 calls; frames have no `filed`; weekly refresh 83 to 1,613 calls (0.2 to 3.4 min) | Bootstrap from `companyfacts.zip` (sequentially with `submissions.zip`, 2 GiB disk limit), weekly daily-index plus `companyfacts` for the filers (14-day window), quarterly zip reconciliation; never `frames` |
| 2 | **Europe source and the Spanish fallback** | 27,839 reports; Spain 100 % (explorer) / 91 % (IBEX 35); DE 0 of 404, CH 3 of 58 with any report; EURO STOXX 50 50 %; ESAP public by 10 July 2027 | filings.xbrl.org now, ESAP later behind the same interface; **no CNMV fallback**; Germany and Switzerland "not covered" until ESAP; **you decide** whether to evaluate the Unternehmensregister (no bulk terms found) |
| 3 | **Quality metric** | A: 92.5 % US / 81.8 % Europe; B: 98.5 % / 96.4 %; C: 52.4 % / 36.7 %; IFRS 18 from 1 Jan 2027 | Operating income / total assets, "no data" when missing |
| 4 | **Concept maps** | section 2 (US: debt has no total tag, 47.9 %) and section 7 (IFRS: debt total 2.4 %, shares 10 to 14 %, gross profit 37 %) | Adopt the drafts with the changes listed; **decide** what a missing debt or dividend means (zero when the statement is present? the draft says yes, flagged "inferred"); keep the unit and convert |
| 5 | **Taxonomy and the order of classification sources** | 11 sectors, 63 industries; SIC 84 % sector / 80 % industry (US); Wikidata 74 % / 42 %; chain 82 % / 60 % (n = 50); Finnhub not measured | SIC (US) → Wikidata for the sector (Europe), industry only if confirmed → Finnhub (provisional) → manual; origin shown |
| 6 | **How extracts are cut and stored** | 10-K 30 of 30 sections; 223 KiB (63 KiB gzipped) a filing; ESEF headings 3 of 20, none complete | US: three sections by Item; Europe: chunks plus tagged notes; no business/risks/outlook promise for Europe |
| 7 | **Universe expansion** | US missing 4,114 (82 %), all quotable in a sample of 50; Europe missing 2,102, about 1,300 addable | Fundamentals by company; instruments only for funnel candidates or on demand (at most about 800) |
| 8 | **Identifiers and publication date** | GLEIF file 95.3 % with Wikidata, 43 manual (4.7 %); `published` 15 %, `date_added` late (934 bulk re-adds) | Weekly file + Wikidata + `identifier_issues`; `published` else `date_added`, marked conservative |
| 9 | **Refresh plan** | US 68 % of annual reports in Feb and March; Europe median 35 reports a week, 1.9 GiB with parallel parsing | US weekly + quarterly; Europe weekly index poll; one report at a time with a streaming reader |
| 10 | **The SEC contact in Azure** | the probe uses a local user-secret; production has none | INV-4 sets its own `Market--Sec--UserAgent` in Key Vault (a project mailbox, never in the repository); **not set now**, nothing in Azure changed |

## Method notes

- The probes and where each answer comes from: `probe-sec universe` (Q4, Q5, Q13), `probe-sec bulk` (Q1), `probe-sec concepts` (Q2, Q3), `probe-gleif` (Q8), `probe-esef coverage` (Q6, Q9, Q13, Q14), `probe-esef concepts` (Q7), `probe-taxonomy` (Q11), `probe-sections` (Q12). Usage: `dotnet run --project tools/Mottainai.MarketTools --`.
- Samples are drawn with a fixed seed from an ordered list, so they can be drawn again. The SEC `User-Agent` comes from the local secret `MarketTools:Sec:UserAgent` and is never printed.
- A review of the probes fixed: the SEC contact format, a ticker-suffix rule that misread common stocks as preferred shares, sources that did not answer being shown as 0 %, ESEF sections ending at their first subheading, unresolved Wikipedia titles, and a stale column header. The SEC runs and the section runs
  are from the corrected tool. The European coverage, identifier and IFRS-concept runs came earlier but do not use the corrected code; the index member lists were rebuilt after the title fix and came out identical.
- `dotnet build` is clean and `src/` is unchanged. In `dotnet test`, 1,069 unit tests pass and one of 722 integration tests fails, `McpMarketToolsTests.AnAnalysis_IsOutOfDateAfterNinetyDays_OrWhenTheAssetClassChanged` (an "out of date after 90 days" check), deterministically on a second run. This branch changes nothing under `src/` or the tests, so it is not caused by it; I did not run it on `main`.

## Sources

- SEC EDGAR APIs and bulk files; EDGAR daily index (SEC fair access: a `User-Agent` with a contact, 10 requests a second at most).
- filings.xbrl.org JSON:API and xBRL-JSON; GLEIF ISIN-LEI relationship file and API; OpenFIGI; Wikipedia and Wikidata (SPARQL).
- Microsoft Learn, [ephemeral storage in Azure Container Apps](https://learn.microsoft.com/azure/container-apps/storage-mounts#ephemeral-storage).
- ESMA, [ESAP phase 1](https://www.esma.europa.eu/press-news/esma-news/esma-launches-data-collection-under-first-phase-esap); Consob, [ESAP](https://www.consob.it/en/web/consob/esap-european-single-access-point-en); XBRL International, [ESAP data collection](https://www.xbrl.org/?p=18869).
- IFRS Foundation, [IFRS 18](https://www.ifrs.org/issued-standards/list-of-standards/ifrs-18-presentation-and-disclosure-in-financial-statements.html); ESMA, [public statement on IFRS 18](https://www.esma.europa.eu/sites/default/files/2026-02/ESMA32-193237008-9180_Public_Statement_IFRS_18.pdf).
