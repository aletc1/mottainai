# Enable Banking spike (S1b): throwaway

Development-only code that connects to Enable Banking, downloads real data and writes it to `.spike-data/` (git-ignored)
so the findings in `docs/spike-enable-banking.md` come from evidence. It is exempt from the Domain/Application/
Infrastructure layering on purpose and is **deleted in S6**, when the callback becomes the real flow. Anything reusable
(JWT signing, models, the client) lives in `Infrastructure/EnableBanking` instead.

Layout of `.spike-data/<app>/<bank>/<yyyyMMdd-HHmmss>/`: `session.json` (the raw `POST /sessions` answer) and one
`dump-<timestamp>/` folder per download with `manifest.json` (calls, statuses, error codes, no data) and
`acc01/`, `acc02/`... holding the raw `details.json`, `balances.json` and `transactions-<pass>-page-NNN.json`.

Nothing here may be logged with bank data: only counts, technical ids and error codes.
