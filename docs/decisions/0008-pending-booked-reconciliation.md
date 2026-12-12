# 0008 · Pending to booked reconciliation

**Status:** accepted (S7). Amends [0001](0001-transaction-deduplication.md) ("Pending to booked (S7)"): pending rows are no longer deleted.

## Context

A bank first reports a card payment as pending and later books it, often with changes: a different date, a tip added to the amount, a fuel hold that books for less, a new
`entry_reference`, or different text. 0001 treated pending rows as a replaceable set and deleted the ones the bank stopped returning. That loses the audit trail (a person's manual
category on the pending row disappears with it) and cannot tell "booked, under another id" from "never happened". The spike's sandbox returned no pending movements at all (every item was
`BOOK`), so the rules below are designed from how pending data behaves in PSD2 banks in general and from **synthetic fixtures**; they are to be tuned on the first real pending → booked
transitions, which the S7 production check is meant to observe.

## Decision

Pending rows are **kept**. Two statuses are appended to `TransactionStatus` (stored as text): `Superseded` (a booked row replaced this pending one) and `Cancelled` (it never booked).
A pending row that a booked row replaced keeps `superseded_by_id`, a composite foreign key `(tenant_id, superseded_by_id)` to the booked row. `missing_from_source_at` marks a row the bank
stopped returning.

Per account, after the matching 0001 already does (same `entry_reference`, then hash and occurrence):

1. **Same `entry_reference`** in both states: updated in place from pending to booked (the row id is kept). Counted as *reconciled*.
2. **Candidates for matching**: pending rows in the window that the bank did **not** return this run (or that were already flagged missing), and booked rows with no reference match that no
   pending row points at yet (inserted this run, or in the window).
3. **A pair is possible** only when: same account, currency and sign; the booked date is between one day before and ten days after the pending date; and the amount is equal, or within
   `max(20 %, 2.00)` **and** the texts are similar. Similarity is token containment, `|A ∩ B| / min(|A|, |B|)`, over counterparty and description normalised like the content hash
   (NFKD, upper case), using tokens of at least three letters and no digits; a threshold of 0.5.
4. **Tiers**: T1 exact amount, at most 3 days apart, similar (or both texts empty); T2 exact amount inside the date window; T3 amount within tolerance and similar.
5. **Tie-break**: all possible pairs are sorted by tier, then smallest amount difference, smallest date difference, highest similarity, then the older pending row (date, then id), and assigned
   greedily one to one. Deterministic. Identical pending rows against identical booked rows are interchangeable, exactly like identical booked rows in 0001.
6. **On a match** the pending row becomes `Superseded` and points at the booked row; a manual category on it is copied to the booked row when that has none; the audit log records
   `transaction.reconciled` with ids, the rule (`reference`, `T1`, `T2`, `T3`) and the day difference, never amounts or text.
7. **A pending row that disappeared and matched nothing** gets `missing_from_source_at` and stays `Pending`; after `Sync:PendingCancelAfterDays` (10) it becomes `Cancelled`. If the bank
   returns it again the flag clears. A hold that books for far less than the hold (fuel, hotels) falls out this way, which costs nothing: pending rows never count in totals ([0010](0010-pending-in-totals.md)).
8. **The pending request starts at** the earlier of the oldest open pending row and the last booked date minus the overlap, at most 90 days back, so old open pending rows are re-read and can
   be cancelled. If the pending request itself fails, nothing is flagged or cancelled.
9. **A booked row is never deleted** because a later fetch lacks it. Inside the incremental booked window (only when that fetch completed): a reference row the bank did not return gets
   `missing_from_source_at`; for a hash group where the bank returned `k` rows and the database holds `m > k`, the `m − k` rows with the highest occurrence are flagged. The flag clears if the row
   reappears. Flagged booked rows still count in totals and appear in the attention area for review.

## Consequences

- Nothing a person decided is lost to a reconciliation, and every reconciliation can be explained from the audit log.
- Wrong matches are possible by design (two similar holds). They only ever link a pending row to a booked row and never change a booked row's amount, so the worst case is a wrong badge, not a wrong total.
- The thresholds (window, tolerance, similarity) are constants to tune once real data exists; they live in one place (`PendingReconciler`) and the ADR is the place to record changes.
- The reconciler is a pure function over rows already loaded, tested without a database.
