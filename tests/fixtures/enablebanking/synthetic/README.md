# Synthetic Enable Banking fixtures

Written by hand for the S5 contract tests: they are **not** captured from any bank. They cover what the Mock ASPSP capture
(`../mock-aspsp`) does not contain: a pending transaction that later settles, an empty page that still carries a
`continuation_key`, an empty result, and the shapes of `GET /application`, `GET /aspsps` and `GET /sessions/{id}`.

The shapes follow the API reference and the sandbox responses; every value is invented (IBANs fail their checksum). When
a real bank is captured and anonymised, its fixtures go next to `mock-aspsp`, not here.
