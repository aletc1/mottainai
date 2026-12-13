# Classification (S8)

How the family's movements get a category and tags, how rules decide, and how bulk changes are proposed, applied and undone. Decisions: [0011](decisions/0011-ltree-hierarchies.md) (hierarchies),
[0012](decisions/0012-classification-precedence.md) (precedence), [0013](decisions/0013-change-sets.md) (change sets). The totals follow [0010](decisions/0010-pending-in-totals.md).

## 1. The model

| | Category | Tag |
|---|---|---|
| Per movement | **one** (`transactions.category_id`) | any number (`transaction_tags`) |
| Totals | a node's total is the sum of its subtree; the parts always add up | cross-cutting views; a movement counts once per node but the children of a tag can **overlap**, and the answer says so (`childrenOverlap`, `overlapCount`) |
| Nature, colour | yes (`nature` inherited when null) | colour |

- Both are N-level trees per family, stored with `parent_id` and a materialised `ltree` path whose labels are ids (a rename never rewrites paths). Depth 8, 5,000 nodes per tree.
- Operations (both trees): create (under a parent, or by **path** such as `Housekeeping/Taxes`, creating the missing levels), rename, move (descendants and cycle check), merge, archive and
  restore, style. Names are unique among siblings. The four built-in roots (`internal_transfer`, `savings_investments`, `refunds`, `uncategorised`) can be renamed and extended, never moved, merged
  away or archived. Archiving hides the node and its whole subtree and keeps every movement where it is; restoring brings back the node itself only (its children stay archived until each is restored, so one archived on its own earlier is never reactivated by surprise). A category takes the kind of the tree it is moved into; a move that would change a category with movements between an ordinary kind and a transfer, saving or refund one is refused (`kind-change-has-movements`): merge it into a category of that kind instead.
- Owner **and** Member may classify and manage the trees and rules; every change records its origin (`Ui` today, `Mcp` in S9) in the audit log with ids and counts only.
- A movement has a `classification_source` (`Manual`, `Rule`, `Mcc`, `System`, null), the `rule_id` that set it, `manual_locked` (a person decided: rules leave its category and type alone) and the
  `change_set_id` that last wrote it.

## 2. Precedence

1. **Manual, locked.** Rules never change the category or the movement type of a locked row. "Hand back to the rules" clears the lock.
2. **Rule**, in ascending priority (a person's rules start at 100, the defaults at 1000 and above). The first matching rule that sets a category wins; tags are the **union** of every matching rule's
   tags. A person's tags are never removed by a rule.
3. **MCC** map (narrowest range), when no rule gave a category.
4. **System**: classifications that predate S8; kept until something above them matches.
5. Nothing: uncategorised.

After a sync only unclassified rows (no source, or MCC only) are evaluated. Re-running the rules over the history is always a reviewed change set.

## 3. The rule language

A rule is `name`, `priority`, `enabled`, `conditions` and `actions`, stored as `jsonb` and versioned (`classification_rule_versions`; editing makes a new version, a rule is never deleted, only
disabled). Conditions are a group, `{"all": [...]}` or `{"any": [...]}`, nested up to 3 levels and 50 conditions; a condition is `{"field", "op", "value"}`.

| Field | Operators | Value |
|---|---|---|
| `description`, `counterpartyName`, `text` (either) | `contains`, `notContains`, `equals`, `startsWith`, `regex` | string; case and accents are ignored |
| `counterpartyIban` | `equals`, `isOwnAccount` | `{"iban": "..."}` on input; stored as `{"hash", "masked"}`. `isOwnAccount` is `true`. `{"fromTransaction": "<id>"}` copies a movement's hash |
| `amount`, `absAmount` | `eq`, `gt`, `gte`, `lt`, `lte`, `between` | number, or `{"min", "max"}`; `amount` is signed (credits positive) |
| `sign` | `is` | `"debit"` or `"credit"` |
| `currency` | `equals` | `"EUR"` |
| `account`, `holder` | `in` | list of ids |
| `mcc` | `in`, `between` | `["5411"]`, `{"from": "5411", "to": "5499"}` |
| `bankTxCode`, `bankTxSubCode` | `equals`, `contains` | string |
| `movementType` | `in` | list of movement types |
| `dayOfMonth` | `between` | `{"from": 25, "to": 5}` (wraps around the month end) |
| `date` | `between` | `{"from": "2024-01-01", "to": null}` (booking date) |

Actions: `setCategory` (id; the API also takes `setCategoryPath` and resolves it on save), `addTags` (ids, or `addTagPaths`), `setMovementType`. At least one.

**Safe regular expressions.** .NET `NonBacktracking` (linear time), a 250 ms timeout (a cold pattern builds its state machine on the first match), at most 200 characters, no lookarounds or back-references. Anything else is rejected when the rule is saved.

**The IBAN is never stored in clear.** The editor takes it once, hashes it with the family's HMAC key and stores the hash and the masked form. The rule JSON, its versions, the preview and the audit
log never hold it. Counterparty IBANs reported by real banks are not always present or verified (ADR 0003), so a rule on a name or a text is a sensible fallback or alternative.

Errors come back as a list of `{location, code}` (a JSON pointer such as `/conditions/all/1/op` and a stable code), never the offending value.

### Housekeeping, the reference scenario

```jsonc
// "Housekeeping salary": the worker's IBAN, money out
{ "all": [ { "field": "counterpartyIban", "op": "equals", "value": { "iban": "ES79 2100 0813 6101 2345 6789" } },
           { "field": "sign", "op": "is", "value": "debit" } ] }
// actions: { "setCategory": "<Housekeeping/Salary>" }

// "Housekeeping taxes": the social-security contribution for domestic employees
{ "all": [ { "field": "text", "op": "regex", "value": "\\b(TGSS|TESORERIA GENERAL|SEGURIDAD SOCIAL)\\b" },
           { "field": "description", "op": "regex", "value": "EMPLEAD[OA]S? (DE )?HOGAR|R\\.?E\\.?E\\.?H" },
           { "field": "sign", "op": "is", "value": "debit" } ] }
// actions: { "setCategory": "<Housekeeping/Taxes>" }
```

`HousekeepingScenarioTests` runs exactly this: three years of monthly payments, preview (no change), apply both to the history, the yearly total of Housekeeping equal to Salary plus Taxes, undo
one, apply again.

### Default rules

Installed per family by `CreateTenant` and, for families that already exist, by the `migrate` verb (`SeedRuleBackfill`, idempotent by `seed_key`, runs in the explicit system scope). Priority 1000 and
above, in this order: own-IBAN internal transfer (`isOwnAccount`, also sets `InternalTransfer`), card settlements, supermarkets, electricity, gas and water, telecoms, insurers, AEAT, IBI and
council, IVTM and DGT, TGSS, payroll. A default rule whose category key is missing or archived in a family is skipped; a family can edit or disable any of them, and the installer never puts a
removed or edited one back. Source: `src/Mottainai.Web/Domain/Classification/rules.es.json`. The default rules are not applied to the history until someone runs **Run all rules** and applies the draft.

### Transfers between the family's own accounts without a counterparty IBAN

The default rule `seed.own-account-transfer` needs the counterparty IBAN, and some banks never send it (in production, none of the first 731 movements had one), so it can never match and both legs of a transfer
would count, the credit as income and the debit as spending. `TransferPairing` finds the two legs without it. It pairs a credit and a debit when **all** of this holds, and otherwise leaves both for a person:

- same family, same currency, same absolute amount, booked (never pending), on **two different accounts**, at most 3 days apart (`TransferPairing.WindowDays`);
- each is the other's **single closest** candidate: a tie, or a second candidate, means "not sure" and nothing is paired (two monthly transfers of the same amount are each paired with their own leg);
- both are still unclassified after the rules: a movement a rule, the MCC map or a person classified, or that is a transfer already, is never touched, and neither is its partner;
- the family's `internal_transfer` node exists and is active.

A pair puts both legs in `internal_transfer` with movement type `InternalTransfer` and source `System`, keeping their tags. Because the source is `System`, a rule the family writes later still decides, and
"Run all rules" does not undo the pair (section 2). Two places use it, both through the change sets of section 4: **Run all rules** adds the legs it finds over the whole history to its draft, so a person reviews them
and applies or undoes them; the **post-sync hook** pairs a new movement with the leg another account's earlier sync already imported, in the run's `PostSync` change set (applied at once, undoable), and never reaches
back to pair two old movements. `transfer_pair_id` is not set: the classification state does not carry it. A transfer whose legs are more than 3 days apart, or whose other account is not connected, stays as
it is; a rule on the counterparty name or text (above) is the way to treat those.

## 4. Change sets

`Draft` (15 minutes) → `Applied` → `Undone`; a draft nobody applied is `Expired`. Kinds: `RuleApply`, `RulesApplyAll`, `Reclassify`, `Manual`, `PostSync`, `Merge`. Origins: `Ui`, `Mcp`, `System`.

- **Propose** computes the target state and stores only the rows that change, each with its `before` and `after` (category, type, source, rule, lock, tags), and a summary: the count, the total
  before and after per category and currency, tags added and removed, type changes, a sample. A preview is the same computation returned without storing anything.
- **Apply** runs in one database transaction in chunks of 1,000 tracked entities, claims the set with the row version, and writes a row only if it still equals its `before`; the others are
  skipped with `changed-since-draft`. Applying an applied set returns it unchanged.
- **Undo** restores a row only if it still equals its `after` (`changed-since-apply` otherwise) and lists the skipped ones. A merge cannot be undone as a whole.
- **Merge** moves the movements (a movement whose type was the one its old category implied takes the one its new category implies; a type somebody chose stays), then the children and rules, and archives the source, all in one transaction. If a movement changed after the plan was made the merge keeps nothing (`changed-since-draft`) and the source stays active.
- **Size limit** counts rows that would change: `Ui` 50,000, `Mcp` 2,000, `System` unlimited (`Classification:{DraftLifetime,MaxItemsUi,MaxItemsMcp}`); over it the request is refused with
  `change-set-too-large` so it can be narrowed.
- A single manual change is applied at once as a one-row `Manual` set. A sync that classifies new rows records one `PostSync` set per run and account, applied.
- Rows are written only for booked and pending movements; superseded and cancelled ones are never touched. A pending row's manual decisions, lock and Manual tags are carried to the booked row that
  replaces it.

Known limit: a sync that writes a row in the milliseconds between the check and the write is caught by the per-row comparison on the next undo, not prevented (`transactions` has no row version).

## 5. Query services (shared with S9 and S10)

| Handler | Purpose | API |
|---|---|---|
| `ListTransactions` | search by text, dates, account, holder, category node **with descendants**, tag node, uncategorised, amount range, sign, movement type, status; sort by date or amount; each row has its category path, type, source, lock, rule and tags | `GET /api/transactions` |
| `GetNodeSummary` | total of a node for a period and its breakdown by direct children (plus a "directly on this node" part and, for the whole category tree, the uncategorised part) | `GET /api/classification/summary` |
| `GetNodeEvolution` | the same by month or year, optionally with the breakdown per bucket; `partial` flags a bucket the history does not fully cover | `GET /api/classification/evolution` |
| tree, rule and change-set handlers | the operations of sections 1 to 4 | `/api/categories`, `/api/tags`, `/api/rules`, `/api/change-sets` |

Rules of the totals: **booked movements only**, the pending ones as a separate subtotal that is never added; **one line per currency**, never summed across currencies; internal transfers are
excluded (unless the node is itself a transfer category); a refund (type `Refund`, original category) nets against its category because the total is a plain signed sum; with a holder, each amount is
weighted by that person's share of the account. The root summary reports the uncategorised count and amount: that is the "% uncategorised" figure to check in production.

## 6. Screens

`/categories` and `/tags` (tree, "move to…", merge, archive, style; no drag and drop), `/categories/:id` and `/tags/:id` (period total, breakdown, table by year), `/rules` and `/rules/:id|new`
(builder or JSON, live preview, apply to history, versions), `/change-sets` and `/change-sets/:id` (history, diff, skipped rows, undo), and the transactions explorer (category and tag columns and
filters, bulk change by selection or by filter, a movement's own classification, "Create a rule from this movement"). A route parameter that is not an id shows "page not found" and never reaches the API.

## 7. Performance

`ClassificationPerformanceTests` loads 50,000 movements (ten years, about 20 merchant names) into a Testcontainers PostgreSQL 17 on the developer's laptop (Docker Desktop, macOS) and times the
shared pipeline. The assertion is only a bound of 120 s per step; the figures are what to compare against.

| Step | Rows changed | Time |
|---|---|---|
| Preview of a rule (scan of all 50,000) | 0 (4,941 match) | 0.7 s |
| Propose that rule | 4,941 | 0.9 s |
| Apply it | 4,941 | 0.9 s |
| Propose "Run all rules" (the defaults and the rule) | 45,059 | 3.3 s |
| Apply it | 45,059 | 7.6 s |
| Undo it | 45,059 | 7.2 s |

The scan reads a projection in keyset chunks of 5,000; the apply and the undo track 1,000 entities at a time. Azure's PostgreSQL has network latency a local container does not, so expect more, but not
orders of magnitude: the cost is a handful of round trips per 1,000 rows. Re-measure in production before relying on the numbers.

## 8. Not in S8

The MCP server and its tools ([mcp.md](mcp.md), S9), the dashboard and its charts (S10), linking the two legs of a transfer by `transfer_pair_id` (the legs are paired and classified, see section 3, but not linked), and cleaning up old drafts and items
(S11). Dragging nodes in the UI is not implemented on purpose: "move to…" does the same without a dependency.
