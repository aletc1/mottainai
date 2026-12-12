# 0013 · Change sets: propose, apply, undo

**Status:** accepted (S8). The MCP server of S9 uses it for every write.

## Context

A rule applied to years of history, or a bulk reclassification, changes thousands of movements. A person (or a model working for them) must see the effect first, be able to apply it atomically, and be
able to take it back.

## Decision

A **change set** (`change_sets`, `change_set_items`) is a batch of changes to classifications:

```
propose ──► Draft ──apply──► Applied ──undo──► Undone
              │ 15 min
              └────────────► Expired   (stored lazily, on the next read)
```

- **Propose** computes, without writing to any movement, what would change and stores the items (`before` and `after` of each movement: category, movement type, source, rule, lock, tags) and a summary
  (count, total before and after per category **per currency**, tags added and removed, a sample). A preview of a rule is the same computation, returned and not stored.
- **Apply** is atomic (one database transaction, chunks of 1,000 tracked entities with the tracker cleared between chunks; no `ExecuteUpdate`, no raw SQL) and **idempotent**: applying an applied set returns
  it. Of two concurrent applies the loser fails on the row version (`xmin`) before writing and answers with the winner's result. A movement is written only if its classification still equals the draft's
  `before`; any other is skipped with `changed-since-draft` and reported.
- **Undo** restores `before` only for movements whose classification still equals the `after` (`changed-since-apply` otherwise) and reports the skipped ones. A merge cannot be undone as a whole (it also
  moves rules and archives a node).
- **Size limits** count *changed* movements, not scanned ones, and depend on the origin: 50,000 from the UI, 2,000 from the MCP (so a model's batch stays reviewable), none for the system. Configuration
  `Classification:MaxItemsUi`, `MaxItemsMcp`, `DraftLifetime`.
- **Origin** is `Ui`, `Mcp` or `System`; the author is the person. The audit entries (`classification.*`) hold ids, counts, codes and the origin: never conditions, names or amounts.
- A **single manual change** from the explorer is applied at once and recorded as a one-movement set (so it shows in the history and can be undone). After each sync, what the rules classified is one
  `System` set per run and account, applied at once, with `sync_run_id`.

## Consequences

- Every classification can be traced to a change set, and any bulk change can be undone, unless someone changed the movement since.
- A sync touching the same movement between the check and the write is not detected (`transactions` has no row version, and adding one would change the S6/S7 import); the window is milliseconds, and
  the item comparison catches it at undo.
- Drafts and their items stay in the database after they expire; a clean-up job is S11's.
