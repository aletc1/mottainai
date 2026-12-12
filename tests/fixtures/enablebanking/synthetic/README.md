# Synthetic Enable Banking fixtures

Written by hand for the S5 contract tests: they are **not** captured from any bank. They cover what the Mock ASPSP capture
(`../mock-aspsp`) does not contain: a pending transaction that later settles, an empty page that still carries a
`continuation_key`, an empty result, and the shapes of `GET /application`, `GET /aspsps` and `GET /sessions/{id}`.

The shapes follow the API reference and the sandbox responses; every value is invented (IBANs fail their checksum). When
a real bank is captured and anonymised, its fixtures go next to `mock-aspsp`, not here.

## Pending and booked pairs (S7)

`pending-hold.json` and `booked-after-pending.json` are one card movement seen twice: first as a pending hold with no reference, then as the booked
movement under a new `entry_reference` one day later. The S7 reconciliation tests (`SyncReconciliationTests`) replay them. They are **synthetic**
because the Enable Banking sandbox returned only booked items (S1b); the first real pending-to-booked pair, anonymised, will be added next to
`mock-aspsp` once production has produced one.
