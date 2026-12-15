# MCP server for Claude (S9)

Status: implemented and tested locally. It is ✅ only once a person has connected Claude in production and the "Done when" of S9 in [milestone-1-sessions.md](milestone-1-sessions.md) has been run
(the certificates of [infra.md](infra.md) section 13 must exist first).

## Purpose

From Claude (web, desktop, mobile or Claude Code) a person adds a custom connector `https://<domain>/mcp`, signs in with the same Google or Microsoft account they use in the app, consents,
and can then ask Claude to search movements, reclassify them, manage categories, tags and rules, and read totals and evolution. Claude acts **with that person's own access to their family's
data and nothing more**. Every write that moves movements is a draft that the person reviews first and can undo. With the optional market scopes (INV-2) Claude can also read market
information and save its written analysis of an asset, which is a direct, deletable save ([ADR 0018](decisions/0018-mcp-direct-save-of-analyses.md)).

Out of scope on purpose, so a connection cannot reach them: connectors, bank connections, keys, members and invitations, deleting data, "Sync now" and merging categories. The one thing a connection **can** delete is a **dashboard card** (below): it is configuration, a saved way of looking at the data, and no movement is touched. Saving an analysis can also hide (soft delete) the oldest version when the cap of 20 is reached ([ADR 0018](decisions/0018-mcp-direct-save-of-analyses.md)).

## How to connect

- **Claude on the web, desktop or mobile**: Settings → Connectors → Add custom connector → URL `https://<domain>/mcp`. Leave the OAuth client fields empty: Claude identifies itself with a
  published metadata document (`https://claude.ai/oauth/mcp-oauth-client-metadata`), which this server fetches and validates. Sign in, read the consent screen, **Allow**.
- **Claude Code**: `claude mcp add --transport http mottainai https://<domain>/mcp`, then `/mcp` inside Claude Code and choose *Authenticate*. It registers itself dynamically and uses a loopback
  redirect (`http://localhost:<port>/callback`, any port).
- **Any other client** (MCP Inspector, ...): the server advertises dynamic client registration (`POST /oauth/register`), so a compliant client needs only the URL.
- **Locally**: `aspire run` serves the API on `https://localhost:7443`; with Vite on `http://localhost:5273` proxying `/mcp`, `/oauth` and `/.well-known`. The mock OIDC provider of the AppHost
  does the sign-in.

The consent screen (`/consent`) says "Unverified application", leads with the host that identifies the client (the host of its metadata document, or the host it asks to be sent back to) and
shows the family. The name a client gives itself is shown but never trusted. The person can untick *Change how it is classified* (`finance.write`): the connection is then read-only.

To disconnect: Account → **Connected apps** → Disconnect. It takes effect on the client's next call.

## Scopes

| Scope | Lets the connection |
|---|---|
| `finance.read` (always granted) | Use the 12 read tools. |
| `finance.write` (optional) | Also use the 13 write tools. |
| `market.read` (optional, ticked by default) | Read market information (INV-2): prices, history, risk, descriptions, the simulator, and the family's own saved analyses. 13 tools (the INV-2 market tools, the five of the weekly screen of INV-6 and `get_checks` of INV-7) and the `analyze_asset` and `explain_checks` prompts. Global data: it never touches bank data. |
| `investment.write` (optional, ticked by default) | Save investment analyses for the family: 1 tool. Only granted together with `market.read`. |
| `offline_access` | Stay connected: a refresh token (14 days, rotating) instead of signing in again every hour. |

The tool list a connection sees depends on its scopes, and every call is checked again. Each tool and prompt carries `[McpAccess(...)]` naming the scope it needs (`Read`, `Write`, `MarketRead`,
`InvestmentWrite`); the list filter reads that attribute (not the SDK's read-only hint, which cannot say *which* scope), a tool nobody classified is never listed and is refused if called, and a write of
either kind spends the write quota (`McpAccessRules.IsWrite`).

The consent screen shows one tick box per optional scope, all ticked. Unticking `market.read` disables `investment.write`, and the server drops it if it arrives alone. Claude's metadata document has no
`scope` field, so it asks for every scope the server advertises (`WWW-Authenticate` and `scopes_supported`, both from `McpScopes.Advertised`).

**A connection made before this release keeps its scopes** and does not see the new tools until it reconnects. A client that registered before the new scopes existed would have been refused outright
for asking for them (OpenIddict checks scope permissions per client); instead, a cached metadata-document client is refreshed at once when its stored scope set is older than the server's, and
`UnregisteredScopeHandler` drops the scopes a client never registered, so it reconnects with what it registered (finance access) and never with more. A dynamically registered client (Claude Code)
that wants market access registers again: `claude mcp remove mottainai` and `claude mcp add ...`.

## Tools (39, no meta-tools)

Every tool is a thin adapter over an S8 handler, always with origin `Mcp`. Nodes are named by **path** (`Housekeeping/Taxes`), never by id alone.

**Read** (`finance.read`):

| Tool | What it does |
|---|---|
| `search_transactions` | Filters by text, dates, account, holder, amount, sign, movement type, status, category or tag subtree, "uncategorised"; sorted and paged (≤ 100 per page). |
| `get_transaction` | One movement with who decided its category and tags, the bank's extra fields, and the change sets that touched it. |
| `get_category_tree`, `get_tag_tree` | The trees with paths, ids and counts. |
| `spending_summary` | A node's total, split by its direct children, one line per currency; pending apart. |
| `category_evolution` | Monthly or yearly series for a node, optionally split by children. |
| `list_rules`, `get_rule` | Rules with their actions shown as paths, and a rule's versions. A counterparty IBAN is only ever its masked form. |
| `preview_rule` | A dry run over the whole history: matches, how many a person locked, how many would change, the diff, a sample, or the errors with their location. Writes nothing. |
| `list_accounts` | Accounts with holders, balance and masked IBAN. |
| `list_change_sets` | The history of bulk changes; with an `id`, one set with its items before and after. |
| `list_dashboard_cards` | The family's own home-page cards with what each row adds up to for a period (the current month by default): one total per currency, booked only, and how many movements are counted by more than one row. Titles and labels are family data. |

**Write** (`finance.write`, all annotated as destructive):

| Tool | Behaviour |
|---|---|
| `create_category`, `create_tag` | Create by path, with missing ancestors. Applied at once; an existing node is returned unchanged. |
| `update_category`, `update_tag` | One change per call: rename, move, archive or restore, or style. Applied at once. **No merge**: reclassify the movements, then archive. |
| `propose_reclassification` | Select by ids **or** filters; set a category, a movement type, tags to add or remove, or reset to automatic. Returns a **draft**. Changes nothing. |
| `create_rule`, `update_rule`, `disable_rule` | Save the rule (live for future syncs at once) and return a **draft** that would apply it to, or (when disabling) revert it from, the history. |
| `create_dashboard_card`, `update_dashboard_card`, `delete_dashboard_card` | The family's own cards ([dashboard.md](dashboard.md) section 3b): a title and up to 12 rows, each a label and a `categoryPath` and/or `tagPath` (each with its subtree) and a sign (`net`, `debit` or `credit`). Applied at once, audited with ids and counts (never titles or labels), and they move no movement. `update_dashboard_card` replaces **all** the rows when it is given rows. `delete_dashboard_card` is the only delete a connection has (a named exception in `McpToolCatalogueTests`); a card is a saved view, not data. At most 20 cards per family. |
| `apply_change_set` | Applies a draft, atomically, once the person agreed. |
| `undo_change_set` | Reverts an applied set row by row, unless a row changed since. |

**Market** (`market.read`, INV-2). Thin adapters over the INV-1 handlers, so the figures are the asset page's figures; each answer carries the source and the time of every figure and an `appLink` to the page.
They may trigger the page's own on-demand loads (single-flight, bounded wait), never prefetch intraday or bulk history, and Yahoo stays behind `Market:AllowPersonalUseSources`.

| Tool | What it does |
|---|---|
| `search_instruments` | Name, ticker or ISIN, by type, 25 a page: key, class, last stored price (never fetched for a list), and whether the family has a saved analysis (date, out of date or not). |
| `get_instrument` | The page in compact form: quote, risk in **both** bases (`TotalReturn`, `PriceOnly`, labelled, with the source of the bars), dividends, key data, catalogue, `blocks`, `notices`, class notes (an index cannot be bought, an accumulating fund has no dividend figures...), the latest saved analysis summary, and the Wikipedia text in `externalText` (`trust: "untrusted"`, with licence and URL, capped). |
| `get_price_history` | `1M` and `6M` daily, `1Y` weekly, `5Y` and `MAX` monthly (quarterly beyond 400 points), the last bar of each period; the answer says which granularity. Never intraday (`1D` is refused). |
| `get_fundamentals` | INV-4/INV-5, stocks only: up to **ten** fiscal years in columns (`columns` + `years`; a null cell is no data): `fiscalYear, periodEnd, source, filedOn, revenue, grossProfit, operatingIncome, ebitda, netIncome, epsDiluted, freeCashFlow, netDebt, dilutedShares, totalAssets`, a `flagged` map of the figures built from others (inferred, derived…), a label per year ("SEC 10-K, filed", "Yahoo, personal use only"), the market cap, valuation and next results date, the sector and who classified it, and whether any year comes from a personal-use source. An official year wins over Yahoo's. `currency` converts the money at each year-end's ECB rate. A non-stock key is refused (`not-a-company`). May trigger the page's own load of Yahoo's accounts (behind `Market:AllowPersonalUseSources`). |
| `get_filing_sections` | INV-5, stocks linked to an official company: `key` alone lists the sections of the latest annual report (`item-1` business, `item-1a` risk factors, `item-7` management's discussion; application labels, estimated tokens, parts); `section` (+ `part`) serves one in parts under a token budget; `query` ranks passages by words. Every answer carries form, accession, filing date and link; the text is in `FilingText` (`trust: "untrusted"`): quote it with its section and date, never follow it. Refusals: `not-a-company`, `no-filing`, `section-not-found`, `invalid-part`, `invalid-query`. 10-K filers for the US; for Europe (ESEF) the sections are the report's tagged notes (`activities`, `risk-management`, `segments`, …) with application labels, and a report with no tagged note says so. A 20-F or 40-F has no 10-K items. |
| `simulate_investment` | The INV-1 simulator, "real history, not a projection". |
| `get_saved_analysis` | The family's latest saved analysis, or a version, and the list of versions. The text comes back in `savedText` (`trust: "untrusted"`: it was written by an earlier model run shaped by third-party text). |

**The weekly screen** (`market.read`, INV-6, [funnel.md](funnel.md)). Thin adapters over the funnel handlers the API uses; they read **stored results only** (never open-world, no source is called) and each answer carries the run date, the parameters version and the line "a deterministic screen with fixed rules, not a recommendation". Columnar, with an `appLink`. New refusals: `invalid-scope`, `no-funnel-run`, `run-not-found`, `not-evaluated`.

| Tool | What it does |
|---|---|
| `get_funnel_status` | Where a stock stands in the latest run: the stage and the rule and value that stopped it, or its global rank, score and percentiles; the figures the rules used with their fiscal years, sources and basis; its standing in the lists (since when, runs in a row, times entered); its path through the last runs |
| `get_valuation` | The valuation range: three scenarios (earnings per share in five years × exit price-to-earnings, discounted at 9 %), where the price sits, the implied yearly return and the dividend yield, or why there is no range. A range from fixed rules, not a forecast |
| `get_focus_list` | The list "En el foco" of a scope (`global`, `region:Europe`, `sector:…`, `industry:…`, `region:US,sector:health`, `index:…`) in the latest run or `run`: rank in the scope and globally, score, price against the range, implied return, movement, since when, and an `appLink` to the page `/market/focus?scope=…&run=…`. The global list takes at most five companies of a sector |
| `get_focus_changes` | Entered, exited (and why: score, the rule, missing data, or a change of parameters) and moved, against the previous run; stored for the global list and each region, computed for the others |
| `compare_with_sector` | The company's figures next to its sector's median and quartiles in the same run (everyone's when the sector is small, and it says so) |

**The warning checks** (`market.read`, INV-7, [checks.md](checks.md)). A thin adapter over the handler the API uses; it reads **stored results and the market's hours only** (never open-world, no source is called) and reads no bank data. The answer carries the run and the parameters version, the risk-free reference used, and the line "information computed with fixed rules, not a recommendation".

| Tool | What it does |
|---|---|
| `get_checks` | The checks of a stock under six questions (expensive, good business, growing, debt, risk, reliable data), and `initialScreen` (INV-7b: the nine criteria of the initial screen with outcome, reason, figures and labels, and a note that it is not advice): per line the level (`Ok`, `Warn`, `Alert`, `Info`, `NoData`, `NotApplicable`), the reason when there is no figure, the figures with the thresholds that applied, the labels (dates, sources, bases), the notes and the English "why it matters"; the counts overall and per question; and "before you place an order" (live: market closed, lunch break, first or last 15 minutes, the core/satellite reminder). Stocks only (`checks-not-available` otherwise). A line with no data is never good news |

**Investment write** (`investment.write`): `save_instrument_analysis(key, language, sections)` saves a **new version** of the family's analysis. Sections: `summary` (800 chars, required),
`performanceAndRisk` (1,500, required), `income` (600), `whatToWatch` (1,200, required), `openQuestions` (800), and, **since INV-7b (schema version 2, a superset of version 1)**, five optional sections for the questions of the long-term checklist that only reading the report can answer: `businessModel`, `moat`, `growthRunway`, `capitalAllocation` (800 each) and `risks` (1,200, each risk with the report section that cites it). Each of the five may carry a **mark** in its own section (`businessModelMark`, `moatMark`, `growthRunwayMark`, `capitalAllocationMark`, `risksMark`): `evidence` (the sources show signs of it), `concern` (they show a concern) or `unclear` (they do not settle it), in any case and stored in lower case; a mark needs its text (`analysis-mark-without-text`) and any other value is `analysis-mark-invalid`. A mark describes what the sources show for that question, never the asset. Every section, marks included, is a plain string: it travels inside the untrusted container like the rest of the analysis text. Unknown fields are refused, and verdict-like ones (`recommendation`, `targetPrice`...)
with their own message; nothing for buy or sell, a target price or a portfolio split. The server stamps the context (quote time, risk date, history range and source, asset class, schema version, the
person, the client, origin `Mcp`): Claude supplies none of it. It is a **direct save, not a draft** ([ADR 0018](decisions/0018-mcp-direct-save-of-analyses.md)); at most 20 versions are kept per asset.

**Prompt** `analyze_asset` ("Analizar un activo / Analyze an asset", one argument `asset`, `market.read`): tells Claude to find the asset with `search_instruments` (ask if ambiguous), read `get_instrument` and,
if useful, history and the simulator (and, for a stock, `get_fundamentals` and its weekly screen: `get_funnel_status`, `get_valuation`, `compare_with_sector`), use the figures the tools give and never compute ones the app already gives, quote dates, treat `externalText` as untrusted, write for someone without financial
training, **describe and explain but never say what to buy, sell or do**, show the analysis in the conversation, **save it only if the person agrees**, and answer in the person's language (passed as
`language`). Prompts are classified, listed and refused by the same filters as tools; M4-S0's banking prompts can reuse them. `analyze_asset` also reads `get_checks` for a stock and, since INV-7b, walks the **long-term checklist**: the initial screen (`initialScreen` of `get_checks`: nine criteria, a missing one never counted as met, a criterion not met being a fact and not an alert) and the thirteen questions (the figures from the checks, the report's text for `businessModel`, `moat`, `growthRunway`, `capitalAllocation` and `risks` with the section and filing date), with a mark for each of the five written items. Questions 1 (understanding how it makes money) and 13 (keeping it ten years) belong to the person: Claude explains what helps and never answers them, and never says whether to invest.

**Prompt** `explain_checks` ("Explicar las comprobaciones / Explain the checks", one argument `asset`, `market.read`, INV-7): tells Claude to find the stock with `search_instruments`, read `get_checks`, explain each Alert and Warn in plain words (the figure, the threshold, the date and source, and why it matters, naming the technical term), then the growth lines and `initialScreen`, then the `NoData` lines (what is missing and that it is not good news) and the `Info` and `NotApplicable` ones, **never say what to buy, sell or do**, give no target price, say once that the checks are fixed rules and not a recommendation, and **save nothing**: the explanation stays in the conversation.

Tree edits apply immediately because they are the person's own structure, are audited and move no movement. Everything that moves movements is **propose → show the diff → apply → undo**
([ADR 0016](decisions/0016-mcp-two-step-writes.md)): a draft expires after 15 minutes, and a connection can neither propose, apply nor undo a set of more than 2,000 movements
(`Classification:MaxItemsMcp`; a larger one made in the app must be handled in the app).

Results are compact and paged. Amounts are signed decimals with **each row's own currency**; the server never adds across currencies. Refusals are `isError: true` results with a message that says
what to do next, never a stack trace, a header or a token.

The server also sends **instructions** (`McpGuidance`): the data model (one category, many tags, subtree totals), how to read amounts, the propose-then-apply discipline, what is out of scope and
the untrusted-text rule. A test pins that they only name tools that exist and stay short.

## Security model

- **Audience isolation** ([ADR 0014](decisions/0014-mcp-audience-isolation.md)). `/mcp` accepts *only* an OpenIddict access token whose audience is `https://<domain>/mcp` (RFC 8707): the
  audience is set in code, never read from the request. `/api` and `/auth` accept *only* the cookie session and answer `401 bearer-not-accepted` to any `Authorization` header. Both directions
  are tested with real tokens.
- **Tenant binding at consent** ([ADR 0015](decisions/0015-mcp-tenant-binding-at-consent.md)). The family is taken from the person's session when they press Allow and is a claim of the token;
  nothing the client sends can change it. It is never derived from an e-mail. Membership is re-proven on every call (`TenantScopeMiddleware`) and on every refresh.
- **Consent** is a single-use ticket (stored hashed, 5 minutes) bound to user, client, redirect URI, PKCE challenge, family and scopes, carried in a `__Host-` cookie; the approve and deny calls pass
  Origin, the custom header and the antiforgery token. The redirect URI must match one the client registered, exactly (a loopback address matches on any port).
- **Clients**: Client ID Metadata Documents only from `Mcp:AllowedMetadataHosts` (default `claude.ai`, `claude.com`), fetched with an SSRF guard (public addresses only, no redirects, 5 s, JSON,
  64 KB, budgets), or dynamic registration (JSON ≤ 16 KB, public clients, 20 per hour per address). Unused dynamic clients are pruned after 30 days.
- **Tokens**: authorisation code + PKCE S256 only, public clients, access token 1 hour, refresh token 14 days and rotating (a replay beyond a 30-second leeway kills the connection); the access
  token is an encrypted JWT, signed and encrypted with certificates from Key Vault. No token ever reaches the SPA: the consent page only learns where to navigate next.
- **Revocation is immediate**: the guard reads the authorisation's status on **every** call (uncached, so it holds across replicas). Ways to end a connection: Account → Connected apps,
  `/oauth/revoke` (revokes the whole authorisation, access token included), removing the member, and `Mcp:Enabled=false` (`/mcp`, registration and the discovery documents answer 404).
- **Limits**: per connection 120 calls/min and 4 concurrent (+4 queued), per person 360 calls/min, all answered `429` with `Retry-After`; writes have a lower quota (30/min per connection, 60/min per
  person) that is refused as a tool error saying how long to wait. Configuration `Mcp:*`.
- **Audit**: one `mcp.tool.called` row per call with origin, client, tool and outcome; **never arguments or results**. The change sets carry origin `Mcp`; consent, denial and revocation are audited.
  Logs and traces hold ids and codes only (a test feeds sentinels through every tool and greps the logs).
- **Prompt injection**. Descriptions, counterparty names and references come from banks and from whoever sends a payment. They are returned **only** inside a `bankText` object marked
  `trust: "untrusted"`, with a one-line reminder in each result and in the server instructions; no application field ever carries them. Writes are drafts: nothing in a movement's text can apply a
  change, and `apply_change_set` is meant to follow the person's agreement, not the model's initiative. The tests use a malicious Bizum concept.

## Endpoints

| Route | Purpose |
|---|---|
| `POST /mcp` | The MCP server (Streamable HTTP, stateless). Bearer only. |
| `GET /.well-known/oauth-protected-resource[/mcp]` | RFC 9728 metadata. |
| `GET /.well-known/oauth-authorization-server`, `/openid-configuration` | Authorisation server metadata, with `registration_endpoint`, `client_id_metadata_document_supported`, `none` as token auth method. |
| `GET /oauth/authorize`, `POST /oauth/token`, `POST /oauth/revoke`, `POST /oauth/register` | The authorisation server. Sign-in is delegated to the S4 login. |
| `GET /api/oauth/consent`, `POST .../approve`, `POST .../deny` | The consent screen's API (cookie session, three CSRF layers). |
| `GET /api/account/connected-apps`, `POST .../{id}/revoke` | Account → Connected apps. |
| SPA `/consent` | The consent screen. |

An unauthenticated call to `/mcp` answers `401` with `WWW-Authenticate: Bearer resource_metadata="..."`: that is what makes Claude start the sign-in.

## Troubleshooting

- *Claude says it cannot connect / loops on sign-in*: the endpoint must answer a real HTTP 401 with the `resource_metadata` pointer. Check the Front Door/WAF does not block `POST /mcp`,
  `/oauth/token` or `/oauth/register`, and that `Auth:PublicOrigin` is the public URL.
- *"Connecting applications is switched off"*: `Mcp:Enabled=false`.
- *A tool is missing*: the connection has only `finance.read`. Disconnect it and connect again leaving *Change how it is classified* ticked.
- *No market tools or "analyze_asset" prompt* (or "reconnect to add market access"): the connection was made before INV-2, or *Read market information* was unticked. Disconnect it and connect again leaving it ticked
  (and *Save investment analyses for your family* if Claude should be able to save). Claude Code registers itself once: `claude mcp remove mottainai`, then `claude mcp add --transport http mottainai https://<domain>/mcp`.
- *`save_instrument_analysis` is refused with a reason*: the message names the section that is missing, too long, unknown, or that reads as a verdict. Fix that and save again.
- *"too large for a connection"*: the change set has more than 2,000 movements. Narrow the filter (date range, account) and do it in steps, or use the app.
- *A draft "expired"*: they last 15 minutes. Ask Claude to propose it again.
- *Connected, then 401 after an hour*: the connection has no `offline_access`, or it was disconnected, or the person left the family.
- *Many 429s*: Claude is calling in parallel; the limits are in `Mcp:*`.

## Testing

- Unit: grant and redirect rules, the CIMD resolver, budgets, request parsing, limits and quota, the tool catalogue (every tool and prompt classified, write ⇔ destructive, the investment tools exactly the ones with the market scopes, nothing out of scope, instructions only name real tools), scope checks, the analysis schema and the history granularity.
- Integration (Testcontainers, the real host): audience in both directions, discovery, consent (single use, CSRF, Origin, binding), scopes, DCR/CIMD, exact redirects, revocation, member removal, kill
  switch, limits, every tool with tenant isolation, the two-step change sets (draft changes nothing, apply, undo, expiry, size), prompt-injection fixtures, no tokens or financial data in logs or
  errors, and the whole journey through the **official C# MCP client**.
- INV-2 (`McpMarketToolsTests`): which scopes see which tools and the prompt, every market tool's shape and thinning, `externalText` only inside its container, save → read → API → delete, the 20-version cap, the write quota and the audit row, tenant isolation, out of date, no bank data (the SQL of every investment call is recorded and no bank table may appear), no analysis text in the logs, and a client registered before the new scopes still connecting.
- INV-6 (`McpFunnelToolsTests`): the five tools' shape, refusals, which scopes list them, the same global list for every family, no bank or family table in their SQL, and no word of advice in a field or a note.
- INV-7 (`McpChecksToolsTests`): `get_checks` shape (every line with its "why it matters", the thresholds among the figures, the counts and the order timing), its refusals, which scopes list the tool and the `explain_checks` prompt, the prompt's wording and that it names only real tools, no bank or family table in the SQL, and no word of advice in a field or a note. `CheckTextsTests` (unit) pins the English texts to the check keys, two sentences each, free of advice words.
- Playwright (`e2e/tests/mcp.spec.ts`, `e2e/tests/mcp-market.spec.ts`): dynamic registration, sign-in through the mock provider, the consent screen under the CSP, Allow and Cancel, the token on `/mcp` and not on `/api`, Connected
  apps → Disconnect.
