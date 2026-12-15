# Dashboard and PWA (S10)

What the family sees when it opens the app: this month against ourselves, any category down to its movements, how a category evolves over the years, and the app installed on a phone. The totals come from the S8
rules ([classification.md](classification.md)) and the pending ones are handled as in [0010](decisions/0010-pending-in-totals.md).

## 1. Metric definitions

Everything below counts **booked movements only**, by booking date, **one block per currency** (amounts of different currencies are never added), after the holder filter of section 2.

| Bucket | Which movements | Shown as |
|---|---|---|
| Excluded | an `InternalTransfer` movement, or a category of a `Transfer`-kind tree (own-account transfers, card settlements) | not counted anywhere |
| **Income** | categories of an `Income`-kind tree (signed sum, so a reversal nets) **plus** uncategorised credits | positive |
| **Spending** | categories of an `Expense`-kind tree and of the `Refund`-kind tree (signed sum: a refund in its category, or a refund with none, **reduces** spending) **plus** uncategorised debits | positive |
| To savings and investments | categories of a `Saving`-kind tree | positive, informational: **not** spending and **not** income |
| Uncategorised | movements with no category **and** the family's "uncategorised" node with whatever hangs from it, merged into one part everywhere (never two bars) | counted by sign, as the last two rows of Income and Spending |

- **Net savings** = income − spending. Money moved to savings and investments is part of the net, not subtracted from it.
- **Savings rate** = net savings / income; "—" when nothing came in.
- **Pending** movements are never in a figure. The home page says "N pending · −X not counted yet" and links to them; lists carry a badge. **Superseded** and **cancelled** ones are not counted or shown.
- **Uncategorised share** = uncategorised spending / spending, reported on the home page so a reader knows how far to trust the split.
- **Fixed / essential / discretionary / variable** is the spending of each category by its *effective* nature (its own, or the closest ancestor's). Spending in a category with none, refunds and the uncategorised part are "No nature set". Each part is a **filter** (`nature=fixed|essential|discretionary|variable|unassigned`): it opens the explorer with only that spending rolled into the nodes, or the movement list. Only expense and refund categories ever match (income, transfer and saving categories have no nature, and `unassigned` is not them): `NatureFilters.Matches` is the one definition, shared by `NatureSpending`, the explorer and the movement filter. In the explorer the totals stay those of the whole period, so "x % of all spending" is honest. On the explorer's card each part has a **tick box** (one part at a time): ticking it narrows the bars to the categories that feed that part, the card stays so another part can be ticked, and unticking goes back to all spending.
- **Every breakdown shows its total, and what the listed parts leave out as one more row** ("Other categories"), so the parts add up. Top categories: each row has its amount, its share of the period's spending and its change against the usual. Income has its own ranking (**Top income sources**), by the category the money was booked under, *not* rolled up to its root: the point is to tell payroll from dividends, and they share a root.
- **Charts show money out as a positive amount**, and the table that sits with a chart has the same numbers. The transaction list and the tree totals keep the bank's sign.
- **Tags** can overlap: a movement counts once per tag node, but the children of a tag can share movements. Every tag view says so, with the count when the API reports one (`childrenOverlap`, `overlapCount`); tag totals are signed (money in minus money out).

### Where did the money go ("change in cash")

`GET /api/dashboard/flow` (`GetMoneyFlow`) reads the period's booked movements as steps, per currency, and the last line is the **signed sum of every booked movement** of the period, which is the change in the balance of the connected accounts:

| Step | What |
|---|---|
| Income, Spending | the home page's figures (`Cashflow`); spending is shown negative |
| **= Income minus spending** | the same figure as the "Net savings" card, before savings, investments and loans |
| one line per direct child of a saving root | savings and investments that moved (for example "Inversión inmobiliaria"), signed: money put in is negative |
| one line per transfer-kind root (not internal transfers) | loans received and repaid, loans granted, transfers to the children… shown even at nothing when the category exists; named after the node, never in code |
| Between your own accounts | movements typed `InternalTransfer` plus the internal-transfer category; about nothing when both sides are connected, and what is left is money that went to, or came from, an account that is not connected |
| **= Change in cash** | the sum of the lines after the net |

Pending movements are apart (the response carries them) and never in a line.

### Today and the family's time zone

"Today", "this month", "in progress" and every `partial` flag use the **calendar date in the family's time zone**, never UTC's and never the browser's: `tenants.time_zone` (an IANA id, `Europe/Madrid` for every family until it says otherwise). Late on the 31st in Madrid it is already the 1st, so the default month is the new one. The server decides it through `TenantToday` (the dashboard handlers and `NodeTotals`); the SPA gets the zone in `GET /auth/me` (`tenant.timeZone`) and uses `todayIn(zone)` for the default period and the date limits. There is no screen to change the zone yet (see `docs/backlog.md`). Booking dates are calendar dates already and are not converted.

### Comparisons (against ourselves)

- **Same period last year**: the same calendar dates one year earlier. While the period is still running (it contains today) it is **to-date**: the same days last year, so half a month is not set against a whole one. If the history does not reach it the card says so; if the history starts inside it the figure is flagged `partial`.
- **The usual** (the average): the mean of the **full months** before the period (up to 12; a month counts only when the history covers all of it), scaled to the length of the period: 1 for a month, 3 for a quarter, 12 for a year, days / 30.44 for a custom range. With no full month there is no average. **Every comparison is an arrow with a signed percentage** ("▲ 10 % vs usual (1.000 €)"), never a ratio: "110 % of what is usual" reads as growth of 110 %, and is a 10 % rise; likewise "71 % of the usual" is a fall of 29 %. **While the period runs the usual is pro-rated to the days gone by** (`DashboardPeriods.ElapsedFraction`: the days from the start to today over the days of the period), so a half month is read against half a typical one: "▼ 25 % vs usual to date (800 €)", where a whole usual month (1.000 €) would give "▼ 36 %" for a month that is not over yet. The trade-off: it assumes spending spreads evenly over the period, so a bill paid on the 1st reads high early in the month. The reference amount is always printed, so a reader can judge. `average.toDate` and `topCategories[].averageToDate` carry the pro-rated figure (null for a finished period).
- A change is shown as an arrow, a signed percentage and the words up/down in text for a screen reader; colour is never the only cue. The savings rate is compared in percentage points.
- The twelve-month chart ends with the month of the period (or today, while it runs). A month that is still running, or that the history does not fully cover, is flagged partial (faded bar, "(partial)" in the table).

## 2. The period and the holder

They live in the address, so a view can be shared and survives a reload: `?p=2026-12` (month), `2026-Q4`, `2026`, `2026-01-05..2026-02-10` (custom), and `h=<member id>` or `h=joint`. Missing or malformed values fall back to the current month and the whole family. The holder is never "me": a link must not mean somebody else; the selector shows "Me" for your own id.

| Holder | Meaning |
|---|---|
| Everyone | the whole family |
| a member | **their share** of each account they hold (S8: the shares of an account add up to 1, so the members add up to the family) |
| Joint accounts | the accounts that have more than one holder, in **full**; a subset of the family's money, not additive with the members |

A person and "joint" are never combined (`invalid-filter`). The **movement list** of a person is every movement of the accounts they hold, unweighted: the page says so, because a joint account is listed in full while the dashboard counts the person's share of it.

## 3. Views

- **Home** (`/`): four figures (income, spending, net savings, savings rate), each with an arrow against last year and against the usual (the "partly covered" notice says when the history starts and, per account, how far back each one reaches), notes on pending and uncategorised, **where did the money go** (one bar per step, each drawn from zero, green for money in and red for money out, and a table with a "Left after" column holding the running balance, ending in the change in cash), the last twelve months, **top spending categories** and **top income sources** with their shares, the **nature split** (each part opens the explorer or its movements), the **biggest movements** of the period (top 10 per currency, either sign, internal transfers left out, each with its category kind and tags; the text is the bank's and is shown as plain text), **your cards** (section 3b), and the banks with **each account and the balance its bank reports**, a total per currency.
- **Explore** (`/explore?tree=category|tag&node=&dir=spend|income&view=bars|treemap&c=`): the category tree one level at a time as bars (name, amount, share of the level), each a link one level down; a breadcrumb back; each row says its share of the parent **and** its share of everything ("82 % of Transporte · 19 % of all"); **at a leaf, the booked movements** with a link to the filtered transactions list. What sits directly on a node that also has children is its own row, so the parts add up to the node. A refund category is shown negative ("reduces spending"). Treemap is the same level as areas, with the bars' numbers as its table. Tags load one level at a time because tag totals overlap.
- **A node** (`/categories/:id`, `/tags/:id`): **by month by default** (last 36), or by year (`?g=year`), stacked by direct child with the total as a line, the previous-year change (only when both buckets are whole), partial buckets starred and faded, a table below with the same numbers and a link to each row's movements, a search box for any category or tag, and the total of the period in force.
- **Categories and Tags** (management): next to each node's movement count, the **booked total of those same movements** (directly on the node, not its subtree; pending ones are counted in the number and left out of the amount), one figure per currency.
- **Accounts**: total per currency, accounts grouped by holder (a person, joint, none), type, balance as the bank reports it, connection status and last import.
- **Transactions**: the filters as chips that clear one by one, a card layout below 640 px, and the S8 bulk actions unchanged.

## 3b. Your cards

A card is how the family follows a concept of its own: a house, its loans, the card settlements with no detail. A **title** and 1 to 12 **rows**; a row is a saved movement filter: a **label**, a **category** and/or a **tag** (each with its subtree; with both, a movement must match both) and a **sign** (`net`, money out only, money in only). Cards belong to the family (every member sees and edits them), at most 20.

- **Totals** are computed, never stored: booked movements, one total per currency, through `TotalsQuery` (so the holder's share and the joint view apply). Internal transfers only count in a row whose category is in a transfer tree. A row on an archived node still totals; **merging** a node repoints the rows that used it.
- **Rows can share movements** (a tag across categories). The card total is the signed sum of the rows, and `overlapCount` says how many movements are counted by more than one row; the card says so, as the tag views do. Pending movements are never in a card.
- **Two columns**: a card is a table with **This period** (the page's period and holder) and **All time** (the whole history, same holder or joint view, same rules, no date limit). The all-time column is a per-card setting, `show_all_time` (default on; the card editor's tick box, `showAllTime` over MCP and the API), and an off card is not even computed for it. Each row and the Total row carry both; `allTimeTotals` and `allTimeOverlapCount` are in the answer. Amounts are green above zero and red below (`amountTone`; the sign is always printed too, so colour is never the only cue).
- **Editing**: in the app (the "Add a card" button and "Edit" on each card: title, rows with a category and a tag picker, reorder, delete after a second confirmation) and through MCP (`list_dashboard_cards`, `create_dashboard_card`, `update_dashboard_card`, `delete_dashboard_card`; [mcp.md](mcp.md)). Every change is audited (`dashboard.card.created|updated|deleted|reordered`) with ids, origin and counts, never titles or labels.
- **Storage**: `dashboard_cards` and `dashboard_card_rows`, tenant-scoped, every reference a composite foreign key with `tenant_id`; nothing cascades, so deleting a card removes its rows first. A card is configuration, which is why deleting one is allowed over MCP.

## 4. Endpoints

| Endpoint | What |
|---|---|
| `GET /api/dashboard/overview?from&to&holder` | per currency: the period's cash flow, `lastYear`, `average` (with `toDate` while running), 12 monthly points, top spending categories and top income sources, nature split, pending; `historyStart`, `inProgress`, and `coverage` (each active account's first and last booked date) |
| `GET /api/dashboard/categories?from&to&holder` | the whole category tree rolled up in one answer (node, parent, net, own net, counts, nature) so the explorer drills down without more calls |
| `GET /api/dashboard/categories?…&nature=` | the same, with only the spending of one part of the split rolled into the nodes (`totals` and `nature` stay those of the period); a bad value is `400 invalid-filter` |
| `GET /api/dashboard/flow?from&to&holder` | the steps from income to the change in cash, per currency (section 1) |
| `GET /api/dashboard/biggest?from&to&holder` | the ten biggest booked movements per currency, with category kind and tags, never the raw payload |
| `GET\|POST /api/dashboard/cards`, `PUT\|DELETE /api/dashboard/cards/{id}`, `PUT /api/dashboard/cards/order` | the family's cards (section 3b); the `GET` takes `from`, `to`, `holder` |
| `GET /api/transactions?…&nature=` | the movement list limited to one part of the split |
| `GET /api/classification/summary\|evolution`, `GET /api/transactions` (S8) | gain `joint=true`; the node page and the tags explorer use them |

`from` and `to` come together (both missing means the current month), at most 3,660 days; `holder` is a member id or `joint`. A bad value is `400 invalid-filter`. Both dashboard endpoints use a handful of grouped queries over `TotalsQuery` and the category tree in memory (`Application/Dashboard`); no schema change. An index that could help, if the grouped scans are slow in production, is in [backlog.md](backlog.md).

## 5. Colour, formatting and accessibility

- A category keeps the colour the family gave it in every view. The ones without take a slot of the validated eight-colour categorical palette (`--series-1..8` in `index.css`, stepped separately for light and dark) in a fixed order among their uncoloured siblings, skipping the slot of their parent. Income and spending use slots 1 and 2. Only `#rrggbb` is accepted from the API.
- **The family's own category colours are not validated as a set.** The built-in template gives its eighteen roots eighteen colours, and the palette validator rejects them as a categorical set (low-chroma greys, and pairs such as the two greens and reds that are hard to tell apart with colour-vision deficiency). Eighteen hues cannot all be told apart by colour alone, which is why a colour is never the only cue: every bar, legend entry and row carries the category's name, and each chart has its table. Only the fallback slots are validated (`validate_palette.js`, adjacent pairs, light and dark: pass).
- The app follows the device's light or dark setting (the `dark` class is set from `prefers-color-scheme`).
- Amounts are es-ES with the movement's own currency, thousands always grouped (`1.234,56 €`); dates are es-ES, in both interface languages (see section 5b). The interface text is English or Spanish.
- Each chart is a `figure` named by its title and described by a sentence; its legend names every series in text; a button swaps in the table of the same numbers; axes are whole numbers under 10,000 and compact above. The explorer's bars are links, so the drill-down is keyboard-first. axe (WCAG 2.1 A/AA) runs on every view at 375 px and at desktop width in the e2e and must report nothing serious or critical.
- Mobile first: a bottom tab bar (Home, Explore, Transactions, Accounts, More), the period and holder controls under the title, no horizontal scroll at 375 px (checked).

## 5b. Languages (English and Spanish)

- **Detection**: the person's stored choice, else the browser's languages in order of preference (`navigator.languages`; `es*` is Spanish, `en*` English), else English. Nothing is stored until the person chooses: auto-detection never writes (the e2e "no token in storage" test keeps `localStorage` empty). The choice is the key `mottainai.lang` in `localStorage` (it is on the privacy notice), and `<html lang>` follows it. The other keys the app keeps there are the market's currency choice and, since INV-8, the last public list of "En el foco" (`mottainai.market.focus.last`, removed on sign-out); all are on the privacy notice.
- **Switcher**: the *Languages* icon (`LanguageSwitcher`, named `Language / Idioma` on purpose) beside the brand at the top left of the app, the sign-in/invitation pages and the legal pages. The legal pages read the same language; they have no toggle of their own.
- **Dictionaries**: `web/src/lib/i18n/messages/{en,es}/<area>.ts`, one module per area, merged in `en/index.ts`. `es` is typed `Messages` (`typeof en`), so a missing or extra key stops `npm run build`. A text with numbers or plurals is a function (`(n) => ...`), because each language has its own plural rule. Components read `const t = useT()`; code outside components takes `t`, or calls `currentMessages()` while rendering, and never keeps a text in a module-level constant (it would freeze the language). A component that shows text calls `useT()`/`useLanguage()` so it renders again on a switch.
- **Not translated**: the family's own data (category and tag names, account names, bank text, member names) and the API's technical codes, which `describeError` turns into text.
- **Formatting**: amounts, percentages, numbers and `dd/mm/yyyy` dates are es-ES in both languages (the family's convention). Month names and "x min ago" follow the interface language (`formatMonth`, `formatMonthShort`, `formatAgo`).
- **Tests**: Vitest and Playwright run in English (`locale: 'en-US'` in `e2e/playwright.config.ts`, `resetLanguage()` before each unit test); `e2e/tests/language.spec.ts` covers detection and the switcher, and `zz-dashboard.spec.ts` runs axe on every view in Spanish too.

## 6. PWA

- The manifest has `id`, `scope`, `display: standalone`, PNG icons at 192 and 512, a maskable 512 and two shortcuts (Explore, Transactions); the document has the `apple-touch-icon`, theme colours for light and dark and `viewport-fit=cover` (the tab bar respects the safe area). The icons are drawn by `web/scripts/generate-icons.py` from the favicon's mark.
- Android and the desktop browsers offer a real **Install** button (the browser's prompt is held until it is asked for); iPhone and iPad have none, so the steps (Share, then Add to Home Screen) are written out. Nothing shows when the app already runs installed.
- Without a connection the cached shell opens, shows a notice, and the first load says so on a page of its own. **The service worker still caches only the app shell**: no `runtimeCaching`, no `/api` response ever, and navigations to server routes bypass the fallback. The e2e looks in every cache and fails on any `/api`, `/auth` or `/banking` entry.

## 7. Tests

Unit (`web`, vitest and Testing Library): formatting, periods, colours, the cash-flow helpers, the explorer and evolution logic, the install prompt, and the components (KPIs, chart figure, explorer drill-down, node page). Integration (`Dashboard/`): every metric rule above, comparisons with a short history, scaling, currencies, the holder weighting, joint, validation, the HTTP shape and **tenant isolation**. Playwright (`zz-dashboard.spec.ts`): the story end to end on a phone and on a laptop with axe and screenshots (uploaded by CI as `dashboard-screenshots`).

## 8. Not in S10

The full evolution with CAGR and inflation (M3), alerts and thresholds, per-person goals, CSV export, and the strict Content-Security-Policy (S11, [backlog.md](backlog.md)).
