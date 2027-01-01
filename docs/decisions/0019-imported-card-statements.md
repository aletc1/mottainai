# 0019 · Imported credit card statements

**Status:** accepted.

## Context

A credit card reaches the app as one charge on the account that pays it, so the family cannot see what was bought. No card account comes through the bank connection; the bank does give a spreadsheet.
Counting both the charge and the purchases would double the spending. A billing cycle need not be a calendar month.

## Decision

- A card is a bank account with no connection, fed by files, linked to the account that pays it.
- The bank charge is **excluded from totals through a link** (`transactions.card_account_id`), not by reclassifying it. Classification, rules and manual locks stay as they are, and it is undone by
  clearing the column.
- Charges stop counting **from a date, whether or not their statement was uploaded** (the family's choice). The risk, spending missing because a file was forgotten, is covered by a check per bill and an
  attention item, not by keeping the charge.
- The check (bill = sum of consecutive purchases) only proposes dates and reports; it never decides what counts.
- Duplicates reuse the counting scheme of [0001](0001-transaction-deduplication.md).
- Debit card exports are refused.

## Consequences

- Totals are dated by purchase, so past months change.
- `bank_connection_id` is nullable. The previous revision reads it as required, which matters only once a card exists, and only the new revision creates one.
- Alternative not taken: exclude a bill only when the movements add up to it. Safer, but a bill with a fee or a deferred refund would stay counted next to its purchases.
