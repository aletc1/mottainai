# 0016 · MCP: writes are propose, show, apply, undo

**Status:** accepted (S9). Builds on [0013](0013-change-sets.md).

## Context

A model can be wrong, and the text it reads (bank descriptions, names of payers) can be written by a stranger. A bulk change made on a model's say-so, or on a sentence hidden in a Bizum
concept, must not be possible without the person seeing it first, and must be reversible.

## Decision

- **Everything that moves movements is a change set** with origin `Mcp`. `propose_reclassification`, `create_rule`, `update_rule` and `disable_rule` return a **draft** (diff in category and tag paths,
  counts and totals per currency, a sample of rows) and change no movement. `apply_change_set` applies it atomically and idempotently; `undo_change_set` reverts it row by row unless a row changed since.
  The server instructions tell the model to show the diff and apply only after the person agrees. The server cannot see that agreement, so what protects the data is the combination of: drafts
  that expire after 15 minutes, a 2,000-movement ceiling, `finance.write` being optional at consent, destructive annotations (clients ask for confirmation), the write quota, and undo.
- **The size ceiling holds at every step.** `Classification:MaxItemsMcp` applies when proposing (S8 already checks it) and, new in S9, when applying and undoing: a set above it, even one proposed in
  the app, is refused with `not-for-mcp`.
- **Tree edits (create, rename, move, archive, style) apply at once** and are audited with origin `Mcp`: they are the person's own structure, they move no movement, and they are reversible by hand.
- **Not exposed**: merging nodes (`MergeNodes` applies immediately and cannot be undone), classifying a single movement (it also applies immediately: `propose_reclassification` with one id gives the
  same result as a draft), applying all rules, drafting a rule from a movement, and everything outside classification (connectors, connections, keys, members, deleting, sync).
- **A saved rule is live at once.** `create_rule`/`update_rule`/`disable_rule` save the rule (a new version) before the draft exists, because the draft is computed from the saved rule. Saving
  never touches a classified movement, and a sync only classifies movements nobody classified yet, so what becomes live is the rule for *future* rows. This is stated in the tool descriptions and in the
  instructions. An invalid rule is not saved: the refusal names where and why (location and code), never the values.
- **S8 services are unchanged.** S9 adds only one request (`ListTransactionChangeSets`, the change sets that touched a movement) and adapters.

## Consequences

- A model that obeys a malicious concept can at worst produce a draft the person sees, or change a category or tag name; it cannot silently reclassify history.
- Merging is a three-step job for the model (reclassify, apply, archive), which is slower but fully undoable.
- A person who wants a large reclassification does it in the app, or in slices.
