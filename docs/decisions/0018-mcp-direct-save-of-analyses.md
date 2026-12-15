# 0018 · MCP: a saved analysis is a direct save, not a draft

**Status:** accepted (INV-2). An exception to the rule of [0016](0016-mcp-two-step-writes.md), with its reasons.

## Context

INV-2 lets a family's own Claude, connected over MCP, read market information and **save its written analysis of an asset**, which the asset page then shows. The app calls no model: Claude
writes the text, the app stores it, shows it with the date of the data it saw, and the person decides.

ADR 0016 makes every MCP write a draft (propose, show, apply, undo) because a classification change can move thousands of movements on the say-so of a model that may have read a
hostile sentence in a bank description. An analysis is a different kind of write.

## Decision

`save_instrument_analysis` **saves directly**, with no draft step, because:

- **It only adds.** A save creates a new version of one row-group; it changes no existing movement, rule, category or tag, and no other analysis. Nothing a family already has is altered.
- **It is visible and removable.** The analysis appears on the asset page for both members, with who saved it and with which client, and any member can delete a version from the app (audited). That is
  the undo, and it is one click, without needing Claude.
- **Its blast radius is bounded.** At most 20 versions are shown per asset and family (older ones are hidden, not destroyed); each save is capped in size; it counts against the same write quota as the other MCP writes (30 a minute
  per connection, 60 per person), is audited as `mcp.tool.called` and as `investment.analysis.saved` (ids, version and counts, never text).
- **The text is inert.** The sections are plain text with minimal markdown, validated against a fixed schema (unknown fields rejected, verdict-like fields such as `recommendation` or `targetPrice`
  rejected by name), stored as given and rendered sanitised, never as HTML. Nothing in the text is ever executed or fed to a model by the app.

The agreement of the person is still asked for, in the prompt and in the server instructions ("show it first, save only if they agree"). As with 0016 the server cannot see that agreement; what
protects the family is that the save is additive, bounded, visible, audited and deletable.

### What stays a draft

Classification writes keep ADR 0016's flow, because they **change existing data in bulk** and are hard to notice afterwards (a category on 2,000 rows). That risk does not exist here.

### What saving the 21st version does

Saving the 21st live version **hides** the oldest one: it gets `deleted_at`, exactly like a delete from the app, and stays in the table. Nothing an MCP write does destroys a row, so a hostile run of
saves (limited to 30 a minute) cannot erase earlier analyses for good. The hidden version disappears from the page and the tools, and its number is never reused. `save_instrument_analysis` is still
annotated **destructive** like the other writes (clients ask for confirmation), because it can hide a version the family could see, and the test that pins "write ⇔ destructive" covers it.
A person's own delete from the app is the same soft delete.

## Consequences

- A hostile description or an injection-like sentence in an asset text can at worst make Claude save a misleading analysis, which the family sees labelled "written by Claude", dated, and can delete.
  It cannot change a movement, a rule or a tree, and it cannot read or write another family's data (`instrument_analyses` is tenant data under the global filter).
- The scopes are separate (`market.read`, `investment.write`, which is only granted together with `market.read`) and optional at consent; a connection made before this release has neither and does
  not see the new tools until it reconnects.
- No investment tool reads bank data: the investment tools send only market and analysis requests (tested by recording the SQL).
- If saves ever need a review step (for example for several families), the schema and the table do not change: a draft state is added in front of the same insert.

## Addendum (INV-7b): schema version 2

The schema grows without changing the decision. Version 2 is a **superset** of version 1 (everything valid before is valid now; rows saved as version 1 read as they did) and adds five optional text sections for the questions of the long-term checklist that only reading the annual report can answer (`businessModel`, `moat`, `growthRunway`, `capitalAllocation`, `risks`), each with an optional **mark** (`evidence`, `concern`, `unclear`) in its own section. Why this shape:

- **Every section stays a plain string**, a mark included, so the validation, the storage (`sections` as a string dictionary), the untrusted container of `get_saved_analysis` and the plain-text rendering work unchanged, and the save is still additive, bounded, visible, audited and deletable.
- **A mark describes what the sources show for one question, not the asset.** It is one of three fixed words, needs its own text, and no section or field name reads as a verdict (the same test that refuses `recommendation` or `targetPrice` covers the new names). Nothing says buy, sell, hold or "suitable".
- **The person keeps the decision.** Two questions of the checklist (understanding how the company makes money, keeping it for ten years) are the person's: the prompt tells Claude to explain what helps and never to answer them, and the page stores nothing about them.
- INV-9 keeps what it still owns: the weekly comment, the comparison of assets and the "out of date" rules (new report, change of stage).
