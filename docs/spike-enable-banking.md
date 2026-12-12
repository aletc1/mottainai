# Enable Banking spike (S1b)

**Status (2026-12-11): sandbox part done; production bank run deferred.** Everything below marked *sandbox* comes from the
Mock ASPSP, which serves synthetic Danske Bank data in DKK: it proves the API behaviour and the tooling, not what your banks
return. The eight questions about real banks are open until the production run, which is deferred until after S3 (real
database) and S4 (authentication). No real bank data has been downloaded yet. **S3 is now in the repository**: the schema adjusted for these findings is in [architecture.md](architecture.md#what-the-spike-changed-in-the-schema); the database is ready, S4 is not.

Method: `GET /dev/eb/*` endpoints and the callback (Development only) drive the flow; raw responses go to `.spike-data/`
(git-ignored); `tools/Mottainai.SpikeTools analyse` prints aggregates only. See [CLAUDE.md](../CLAUDE.md).

## 1. What the sandbox run proved

| Area | Finding |
|---|---|
| Authentication | RS256 JWT with `kid` = application id works against `https://api.enablebanking.com` for a sandbox app. A wrong application id answers `403`; a right id with the wrong key answers `401 {"code":401,"message":"Wrong signature"}`. Neither error carries an `error` code, so a client cannot rely on one. |
| Application | `GET /application` reports the app as active, `SANDBOX`, with the registered redirect URL, 29 countries and services `AIS` and `PIS`. |
| Flow | `POST /auth` → bank → `/banking/callback` → `POST /sessions` → details, balances and transactions all work. The session stays `AUTHORIZED` and a balances call on it returns 200. |
| Banks (ES, sandbox listing) | Banco de Sabadell, BBVA, Mock ASPSP and Genome. All four list `maximum_consent_validity` = 15 552 000 s (**180 days**), PSU types `personal` and `business`, one `REDIRECT` method per PSU type and no `required_psu_headers`. The production listing may differ: re-check it. |
| Mock ASPSP | Starts with **no accounts**: a session then has none, or an account without transactions. Data is added in the Control Panel (a sample file upload gives about 395 transactions). The mock has no credentials. |
| Pagination | Pages can be **empty and still carry a `continuation_key`** (seen on the `PDNG` pass: six empty pages, then a last empty page without key). A client must follow the key until it is null and not stop at the first empty page. |
| `strategy=longest` | Returned an **empty page with no key** while the account held transactions from 2021. An explicit `date_from=2021-01-01` with the default strategy returned all 395. So `longest` cannot be trusted alone. |
| Fields present (sandbox, 395 transactions) | `entry_reference` 100 %, `bank_transaction_code` 100 %, `value_date` 100 %, `remittance_information` 100 %, `merchant_category_code` 43.5 %, creditor name 44 %, debtor name 6 %. **Absent**: `transaction_id`, `transaction_date`, `balance_after_transaction`, counterparty IBANs. All booked (`BOOK`); an explicit `PDNG` pass returned none. |
| Codes (sandbox) | `bank_transaction_code` is a code/sub_code pair of descriptive labels (for example `MerchantCardTransactions/Point-of-Sale(POS)Payment`), not numeric codes. That is a Danske convention and tells us nothing about Spanish banks. |

## 2. The eight questions

| # | Question | Status |
|---|---|---|
| 1 | Accounts a connector accepts, and what happens beyond the quota | **Deferred** (production). The docs give no number for restricted mode. |
| 2 | Are `CARD` accounts exposed? | **Deferred.** The Mock ASPSP can be given a `CARD` account by hand, which only tests our tooling. |
| 3 | `merchant_category_code`, `bank_transaction_code`, `remittance_information` quality | **Deferred** for real banks. Sandbox numbers are in section 1. |
| 4 | History depth of the first download | **Deferred.** Sandbox shows `longest` is unreliable; see decisions. |
| 5 | Bizum, SEPA direct debits, card purchases and settlements, own transfers | **Deferred.** The classifier and templates are ready, tuned to Spanish wording and untested on it. |
| 6 | Does a second connector invalidate the first session (Redsys)? | **Deferred.** `/dev/eb/sessions` already probes balances on every saved session to test it. |
| 7 | `maximum_consent_validity` per bank | **Partial:** 180 days for BBVA and Sabadell in the sandbox listing (production not checked). |
| 8 | Can a production app's redirect URLs be edited? | **Deferred.** Needs your Control Panel. |

## 3. Decisions and impact on S5–S8

Already decided from the sandbox run:

- **S5 client** (implemented: [enable-banking-client.md](enable-banking-client.md))
  - Return raw bodies and store them (`jsonb`): unknown fields are what the spike looks for. Keep the models tolerant.
  - Follow `continuation_key` until null whatever a page contains, with a page cap and repeated-key guard.
  - Never retry `POST /sessions` (single-use code). Do not rely on an `error` code being present in error bodies.
  - Do not depend on `strategy=longest`: try it, then fall back to explicit windows (10, 5, 2, 1 years, 90 days; a bank refuses a window it cannot serve) and record which worked. The sandbox ladder lives in `Spike/EnableBanking/SpikeDumper.cs`.
  - PSU headers are all-or-none: send them only when the user is present, and stop sending them for the run if the bank rejects them.
  - Timeouts and open circuits are not `HttpRequestException`: treat any failure of one call as that call's failure, not the whole sync.
- **S7 sync**
  - Save the session before downloading, and make the download re-runnable inside the one-hour full-history window without a new authorisation.
  - Dedupe cannot rely on `transaction_id` or `balance_after_transaction`; in the sandbox only `entry_reference` is always there. Re-check with real banks.
- **S8 classification:** the sandbox gives MCC on 43.5 % of transactions only; keep MCC as a hint, not a requirement.
- **Credit-card statement import in M2:** **no change yet.** The Ideation plan already assumes it is a priority until real `CARD` evidence says otherwise. Revisit after the production run.

### Changes to apply in the Ideation docs (outside this repo)

- `10-sesiones-milestone-1.md`, S1b: mark the sandbox part done and move the production questions to after S4.
- `08-arquitectura.md`: S5 section gets the pagination, `longest` and error-code rules above (they are implemented and written down in [enable-banking-client.md](enable-banking-client.md)).

## 4. Deferred: the production bank run

Planned for after S3 and S4, in this order (details to be re-confirmed then):

1. Create the Production app(s) and upload their certificates; link the accounts in the Control Panel for all apps first (Q1: try one more than expected and note what the panel says).
2. Connect one bank at a time through `/dev/eb/connect`; run `analyse` after each; use `/dev/eb/dump?dateFrom=` if a download is short.
3. Q6 last, per bank: connect the same bank through a second app and compare `/dev/eb/sessions`.
4. Q8 in the Control Panel.

Before it:

- Fill `own_names` in `.spike-data/private-terms.json` and set `EnableBanking:Spike:PsuIpAddress`.
- **Open point:** the spike code is slated for deletion in S6, and raw dumps go to disk. If the run happens after S3/S4 to land real data in the database, decide whether it uses the spike endpoints (before S6) or the S6 flow, and where raw responses are stored.
- `.spike-data` lives inside this worktree: point `EnableBanking:Spike:DataPath` at a durable folder first, or a deleted worktree loses the dumps.
