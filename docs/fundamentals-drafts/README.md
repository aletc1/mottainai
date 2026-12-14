# Draft mapping files for the fundamentals sessions (INV-3 → INV-4 / INV-5)

Drafts written during the spike (`docs/spike-fundamentals.md`). They hold **concept names, priorities, codes and labels only**: no company, no figure, no filing text.
They are inputs for INV-4 (US) and INV-5 (Europe), to be turned into seed data and code there; they are not read by the application. The spike's probes (`tools/Mottainai.MarketTools`) read
them, so the report measures exactly what is committed here.

| File | What it is |
|---|---|
| `us-gaap-concepts.json` | For each figure the funnel and the checks need, the candidate `us-gaap` (and `dei`) concepts in priority order, the unit and whether it is a flow or a balance |
| `ifrs-concepts.json` | The same with `ifrs-full` concepts, plus the marker concepts that tell an income statement by function from one by nature |
| `taxonomy.json` | The proposed sectors and industries (codes, Spanish and English names) and how the funnel treats each (`included`, `excluded-financial`, `excluded-reit`) |
| `sic-map.json` | Four-digit SIC ranges to industries; the narrowest range wins; a code with no range is unmapped |
| `finnhub-industry-map.json` | Finnhub's `finnhubIndustry` labels to a sector and, where the label is specific enough, an industry |
| `wikidata-industry-map.json` | Wikidata industry (P452) items to a sector and, where specific, an industry |

All of them are **drafts**: the report says how well they performed and what to change before they become seeds.

**INV-4 note.** `taxonomy.json` was copied into the application (`src/Mottainai.Web/Application/Market/Classification/taxonomy.json`, embedded) and is now the source of truth; a unit test and a web test check that the dictionaries name exactly its keys. `sic-map.json` and `wikidata-industry-map.json` wait for INV-5. The Yahoo industry map is a new draft built before Yahoo could be measured.
