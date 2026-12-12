# 0010 · How pending movements affect totals

**Status:** accepted (S7). S10's dashboard inherits it.

## Context

A pending movement is not final: the bank may change its amount or date when it books it, or drop it ([0008](0008-pending-booked-reconciliation.md)). If pending rows counted, a month could
change after it closed, and a payment would be counted twice for a moment (the pending row and the booked row it becomes).

## Decision

- **Totals, monthly summaries and closed months count `Booked` rows only.** (`GetAccountSummary` already does.) A closed month changes only when a booked movement arrives with a booking date in it.
- **Pending** rows appear in lists with a badge. A month summary shows them separately, as a count and a subtotal that are never added to the total.
- **`Superseded` and `Cancelled`** rows are never counted and are hidden from the default list; `?status=` shows them.
- **Booked rows flagged `missing_from_source_at`** still count (the bank did book them; the flag may mean a reversal) and carry a "review" badge and the filter `?flag=missing`. A person decides.
- **Balances** are the bank's own figures. An `ITAV` (available) balance includes holds, a `CLBD`/`ITBD` one does not; they are shown as the bank reports them and never recomputed from pending rows.

## Consequences

- Totals never double count a payment that is pending and booked at the same time.
- During the days a payment is pending, the family's totals lag the bank's available balance by that amount; the pending subtotal makes the difference visible.
- A manual category set on a pending row is carried to the booked row that replaces it (0008), so it is not lost when the total starts to count it.
