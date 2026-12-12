# 0001 · Transaction deduplication

**Status:** accepted (S3). The scheme is ready for either answer to the open question below; sandbox data cannot settle it.

## Context

Synchronisation (S7) downloads the same movements again and again (a 7-day overlap, retries, a second family member connecting the same
account). The sandbox only ever had `entry_reference` on every transaction; `transaction_id` and `balance_after_transaction` were absent, so
they cannot be the key. Real banks may send no `entry_reference`. And legitimate identical transactions exist: two coffees for the same
amount, in the same place, on the same day. A plain content hash would merge them and lose money from the totals.

## Decision

1. **The bank gives `entry_reference`**: unique partial index `(bank_account_id, entry_reference) WHERE entry_reference IS NOT NULL`. Sync upserts on it.
2. **It does not**: `content_hash` = SHA-256 of `v1|booking date|signed amount|currency|description|counterparty|bank code|bank sub-code`, each text field
   normalised (Unicode NFKD, no diacritics, upper-case, single spaces) and length-prefixed (`<length>:<text>`), so a `|` inside a text cannot make two
   different splits of the fields collide. A plain hash, not an HMAC: it only hashes what the row stores.
   The date is part of it, so the occurrence counter below is per day.
3. **Identical rows** are told apart by `occurrence` (0, 1, 2, …): unique partial index
   `(bank_account_id, content_hash, occurrence) WHERE entry_reference IS NULL AND status = 'Booked'`.
   **The hash is computed once, at ingest, from the bank's original text** (normalised as above), and never recomputed from what the database stores: the
   stored `description` and `raw` have their IBANs masked, so a recomputation would differ. Whenever the input or the normalisation changes, bump the
   version prefix (`v1` → `v2`) and handle old rows explicitly; a silent change would break deduplication of everything already loaded.
4. Which row is "the nth" does not matter: identical rows are interchangeable. Sync only compares counts. If the bank returned `k` rows with
   hash H on a day and the database has `m`, it inserts occurrences `m … k-1`. This is only right if the window is complete, so **S7 must fetch
   whole-day windows** per account.

### Pending to booked (S7)

> **Amended by [0008](0008-pending-booked-reconciliation.md) (S7):** pending rows are no longer deleted; they are kept, reconciled to booked rows and marked `Superseded` or `Cancelled`. The text below is the original design.

- Same `entry_reference` in both states: a plain upsert.
- Otherwise pending rows are a **replaceable set**, which is why they are outside the hash index (their text and dates often change on
  booking). In each window S7 upserts the pending rows returned, deletes pending rows the bank no longer returns, and inserts booked rows through
  rule 3. Before deleting a pending row it moves a manual category to a booked row with the same account, amount and a date within a few days.
- **A booked row that disappears** (a reversal): S7 never deletes booked rows by itself, because that would shift every occurrence number after
  it. It records the discrepancy in `sync_runs` and leaves it to the balance reconciliation (M2, A7).

## Consequences

- One real account is one `bank_accounts` row whoever connected it (unique `(tenant_id, eb_identification_hash)` and, when present,
  `(tenant_id, iban_hash)`), so its transactions are deduplicated once and not per connection.
- Tests: `DeduplicationTests`. **Open:** how often real banks omit `entry_reference` (spike question 3, deferred to the real-bank run).
