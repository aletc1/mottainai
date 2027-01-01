# Imported credit cards

A card bought things one by one; the bank account only shows one charge for them. Importing the card's spreadsheet gives the detail, so the charge stops counting and the purchases count instead,
on their purchase date. Decision: [0019](decisions/0019-imported-card-statements.md).

## 1. What a card is

A `bank_accounts` row of kind `Card` with no bank connection (`bank_connection_id` null), plus the account that pays it (`settlement_account_id`), the text that tells its bill apart
(`settlement_text`), and two dates:

| Date | Column | Meaning |
|---|---|---|
| Take purchases from | `purchases_from` | Earlier rows of a file are not imported: the bill that paid them still counts. |
| Stop counting bills from | `charges_ignored_from` | Every matching charge from this date on stops counting, whether or not its statement was uploaded. |

Holders and shares are copied from the paying account and can be edited. Two cards paid from one account need bill texts of which neither contains the other. The kind cannot change. Only euro accounts can pay a card.

## 2. How a bill stops counting

Every debit of the paying account whose description or counterparty contains `settlement_text` (case and accents ignored), dated from `charges_ignored_from`, gets
`transactions.card_account_id`. `TotalsQuery` leaves those rows out of every total (transfers kept or not). The account's own balance and monthly summary still include them. The category, the rules
and any manual choice on the charge are not touched, so "Run all rules" cannot bring it back, and unlinking is only clearing the column. Lists show a badge; MCP returns `billedToCardAccountId`.
Charges a later sync brings are linked by `CardSettlementStep`.

## 3. Statements

CaixaBank card export (`.xls` or `.xlsx`, at most 1 MB and 5,000 rows): `Fecha | Establecimiento/concepto | Estado | Importe`, dates `dd/MM/yyyy`, purchases positive (the sign is flipped on
import), euros. Lines of 0,00 are skipped. Only the state `Resto` is known; another one is refused, as is any other layout. A **debit** card export (Santander "DEBITO") is refused: its purchases are already in the account.
No other bank's credit export is read yet (see [backlog.md](backlog.md)).

The file is read in memory and discarded; an `.xlsx` that would expand past 20 MB, an encrypted one, and a sheet wider than 20 columns are refused. No card number or holder name is kept, and nothing of it is logged. The card number is not in a CaixaBank file, so the person picks the card; the preview
warns when none of the card's bills adds up with the file, and when no charge of the paying account carries the card's text (the purchases would then count on top of the bill).

Duplicates follow [0001](decisions/0001-transaction-deduplication.md): date, amount and concept are hashed and counted, so a file that overlaps an earlier one adds only what is new, and two
identical purchases on a day are both kept. An IBAN in a concept is masked before anything is hashed or stored. Imported rows have source `FileImport`, go through the same post-sync steps as a sync (type and rules), and a credit is a `Refund`; one no rule classified
goes to the refunds category, so it is never income.

## 4. Checking the dates

`BillingCycleMatcher` looks, for each bill (charges within three days are one), for consecutive purchase dates that add up to it to the cent, allowing a refund to be left for the next bill. No
closing day is assumed. It proposes the two dates at the first import, lists each ignored bill as *adds up*, *differs by* or *no movements uploaded*, and raises a `card` item in
`GET /api/attention` when the latest ignored bill is not explained. It never decides what is counted.

## 5. API

| Method and path | What |
|---|---|
| `POST /api/cards` | `{settlementAccountId, name, settlementText}` |
| `GET /api/cards/{id}` | The card, its movement range and each ignored bill with its check |
| `PUT /api/cards/{id}` | Name, text and the two dates; links again at once |
| `DELETE /api/cards/{id}` | The card, its movements (with their tags and history) and its links: the bills count again. Family Owners only |
| `POST /api/cards/{id}/imports/preview` | Multipart `file`, optional `purchasesFrom`, `chargesIgnoredFrom`: what it would add |
| `POST /api/cards/{id}/imports` | The same, saved |

## 6. Known limits

- If the bank changes a row's date or text between two exports, it is imported twice.
- Moving a date **later** does not remove movements already imported: the bills count again while the purchases stay. Delete the card and import again instead.
- A single movement cannot be deleted; only the whole card.
- Spending moves from the month of the bill to the month of each purchase, so past monthly figures change.
