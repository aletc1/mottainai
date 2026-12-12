# 0012 · Who decides a movement's classification

**Status:** accepted (S8).

## Context

Several things can classify a movement: a person, a rule, the MCC code the bank sent, what was there before the rules engine existed. They must not fight, and a person's decision must survive
every automatic run (import, "run all rules", a rule edit).

## Decision

For each movement, from strongest to weakest:

1. **Manual, locked.** A person set the category or the movement type, for one movement or many. `manual_locked = true`: **rules never change that movement's category or movement type.** "Reset to
   automatic" clears the lock and the person's category, and the rules decide again. Setting only a movement type locks the movement too (the lock protects both).
2. **Rule.** Enabled rules, ascending `priority` (ties: older id first). User rules default to priority 100; seed rules are 1000 and up, so a person's rule beats a seed rule.
   - **Category:** the first matching rule that has `setCategory` (a rule with only tags does not stop a later one from setting the category). A rule that points at an archived category does nothing for the category.
   - **Movement type:** the first matching rule that has `setMovementType`; otherwise a category of kind Transfer, Saving or Refund implies InternalTransfer, Saving or Refund; otherwise the sign (negative: Expense, otherwise Income).
   - **Tags combine as a union**: every matching rule adds its tags (`source = Rule`, `rule_id` = the highest-priority rule that adds it). A re-evaluation removes only the Rule tags that no rule adds any more.
     **A person's tags are never removed or replaced by a rule**, and rule tags apply to locked movements too: the lock protects the category and the type, tags cross-cut.
3. **MCC.** The `mcc_map` range that contains the code and is narrowest, mapped to the family's category with that key (an archived or missing category gives nothing).
4. **System.** A classification that predates the rules engine (the S8 migration marks them `System`). It stays until a rule, the MCC map or a person replaces it; the engine never produces it.
5. Nothing matches: no category (uncategorised).

Editing or disabling a rule does not touch classified movements. Applying it (a previewed change set) evaluates, with the **full** engine, every movement the new version matches plus every
movement it classified before (`rule_id`, or one of its tags), so a movement it no longer matches falls back to the next rule, the MCC map or nothing.

**Scope:** booked and pending movements. A pending movement that a booked one replaced (`Superseded`) and a `Cancelled` one are never touched. When a booked movement replaces a pending one, what a
person decided about the hold (category, type, lock, tags) is carried to it.

**After a sync** (the post-sync hook) only the movements nobody has classified yet are evaluated (no source, or only the MCC map): a rule's or a person's earlier choice is never revisited by an
import. Re-running the rules over the history is a person's action ("Run all rules": preview, then apply).

## Consequences

- A rule edit can never silently override a person.
- A person's rule always beats a seed rule, and the family can edit or disable any seed rule (a disabled or edited seed rule is not put back by the installer).
- "Which rule classified this?" is answered by `rule_id`, and the change set that last touched it by `change_set_id`.
