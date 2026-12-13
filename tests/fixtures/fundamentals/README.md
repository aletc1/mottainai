# Synthetic fixtures for company fundamentals (INV-3, used by INV-4 and INV-5)

**Everything here is invented.** The companies, CIKs, LEIs, identifiers, figures and dates are made up, shaped like the real payloads. No real filing, response or number is in this
folder, and none may be added: the repository is public (CLAUDE.md, "Fixtures are synthetic"). `dotnet run --project tools/Mottainai.SpikeTools -- check-fixtures` must pass.

| File | Shape | What it exercises |
|---|---|---|
| `sec/companyfacts-plain.json` | SEC `api/xbrl/companyfacts`: `facts` → taxonomy → concept → `units` → facts with `accn`, `fy`, `fp`, `form`, `filed` | Five calendar fiscal years of every figure of the US GAAP concept map, one 10-K a year |
| `sec/companyfacts-traps.json` | the same | A fiscal year ending in September, a 52-week year, a year restated by the next 10-K (same period, other value, later `filed`), a period stated unchanged in two filings, quarterly and year-to-date facts of the same concept, a three-month fact inside a 10-K, a figure in a unit other than USD |
| `sec/frames-annual.json`, `sec/frames-instant.json` | SEC `api/xbrl/frames`: one concept, one calendar period, one fact per company | A duration frame and an instant frame. **A frame fact has no `filed` date**: it cannot answer "the value known on date X" |
| `esef/xbrl-json-by-function.json` | xBRL-JSON as served by filings.xbrl.org | An income statement by function (cost of sales, gross profit, operating profit), `ifrs-full` concepts, a dimensional fact that must not be taken for the total; instants are written as the day after, a duration's end is exclusive |
| `esef/xbrl-json-by-nature-extensions.json` | the same | Costs by nature: no gross profit and no `ifrs-full` operating profit; the issuer's own concept (`fx:` prefix) carries its operating result |
| `esef/definition-linkbase-anchor.xml` | an ESEF extension definition linkbase | The `wider-narrower` arc that anchors the issuer's own concept to `ifrs-full:ProfitLossFromOperatingActivities` |
| `esef/filings-index-page.json` | filings.xbrl.org JSON:API `filings` with `include=entity` | Three reports of two invented entities, one with a `published` date and the others without it (as in the real index) |

The probes read them: `probe-sec concepts --input tests/fixtures/fundamentals/sec` and `probe-esef concepts --input tests/fixtures/fundamentals/esef`.
