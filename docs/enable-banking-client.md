# Enable Banking client (S5)

A tested client for the Enable Banking AIS API, and the key service behind it. It has no UI, no bank connection flow and no sync: S6 (connectors,
connecting banks) and S7 (sync) build on it. API reference: <https://enablebanking.com/docs/api/reference/>. Where the reference and the real
responses captured in the spike disagree, the real responses win and the difference is written down here.

## Layers

```
Application/Banking/                  IBankDataProvider, DTOs, IConnectorKeyService, BankProviderException and subclasses, TransactionPaging
Infrastructure/EnableBanking/
  EnableBankingClient                 raw HTTP: returns the response body untouched, throws BankProviderException
  EnableBankingBankDataProvider       IBankDataProvider: client + mappers + bank adapters
  Mapping/EnableBankingMapper         pure functions JSON -> Normalized* (transactions, accounts, balances)
  Mapping/EnableBankingSessionMapper  pure functions for /application, /aspsps, /auth, /sessions
  Adapters/                           what is specific to one bank (IAspspAdapter, registry, Mock ASPSP)
  EnableBankingJwtProvider            RS256 JWT per connector, cached in memory
  Signing/                            IJwtSigner: KeyVaultJwtSigner (Azure), PemJwtSigner (development and sandbox)
  Keys/                               IConnectorKeyService over Key Vault certificates
  EnableBankingErrorMapper            the one place where an error response becomes a domain exception
  EnableBankingTelemetryHandler       the only log line of a call
```

A call is `provider.Method(new BankCall(connector, aspsp, psu), ...)`. `BankConnector(ApplicationId, KeyReference)` says who signs: the application id is the
JWT `kid`, the key reference names the key (the Key Vault certificate `eb-<id>` in Azure, an `EnableBanking:Apps` name for a local PEM). The caller always
passes `PsuContext` explicitly, only when the user is present; nothing is inferred globally.

## Normalised model and what stays out of it

- **Amount**: `CRDT` is positive, `DBIT` negative, `decimal`, with a three-letter currency (`Money`). The API amount is always positive: a negative one, an unknown
  indicator, more than two decimals or a bad currency is **skipped** (`BAD_AMOUNT`) and listed in `NormalizedTransactionsPage.Skipped`, never guessed.
- **Status**: `BOOK` is Booked, `PDNG` Pending. `CNCL`, `HOLD`, `OTHR`, `RJCT` and `SCHD` are skipped (`UNSUPPORTED_STATUS`); none was seen in the sandbox, so
  this is to be revisited with real banks.
- **Dates** (`DateOnly`): booking date falls back to value date and then transaction date, and `BookingDateSource` says which one was used; none at all is skipped
  (`NO_DATE`). A date-time is read by its first ten characters.
- **Counterparty**: the creditor on a debit, the debtor on a credit. Only a well-formed value of the `iban` field becomes a masked IBAN plus the keyed hash of S3;
  BBAN, card numbers and anything under `other` are never read as IBANs. Names and descriptions go through `RawPayloadSanitizer.MaskIbansInText`.
- **Description**: the `remittance_information` lines joined with a space, whitespace (no-break spaces and line breaks included) collapsed.
- **MCC** is kept only when it is four digits. `bank_transaction_code` is kept as free text (code, sub code, description). `entry_reference` and `transaction_id` as sent.
- **Account**: `cash_account_type`, currency, name, product, details, usage, `uid`, `identification_hash`; the IBAN comes from `account_id.iban` only.
- **Balances** keep the bank's sign and type (`ITBD`, `ITAV`, `OTHR`, `CLBD`...). A balance that cannot be read fails the call (`MALFORMED_RESPONSE`): there are few and
  none may be dropped silently.
- **`RawJson`** on every item is the item exactly as received (`JsonElement.GetRawText`), byte for byte. It holds full IBANs, names and amounts: it lives in memory
  only, and S7 must pass it through `RawPayloadSanitizer` before storing anything (invariant 8). No normalised field holds a clear IBAN, and every DTO prints only its
  type name in `ToString`.

## Signing: two modes

The JWT is `RS256`, header `kid` = application id, claims `iss=enablebanking.com`, `aud=api.enablebanking.com`, `iat`, `exp`. It lives one hour (the API accepts up to 24 h;
`Rs256Jwt` refuses more) and is cached per connector until five minutes before it expires; concurrent callers share one signing, so Key Vault is called about once an hour.

| Mode | Used | Where the private key is |
|---|---|---|
| `KeyVault` | Azure (default when `KeyVault:Uri` is set) | A Key Vault certificate `eb-<connector id>` with a **non-exportable** RSA key. `KeyVaultJwtSigner` sends the 32-byte digest to `CryptographyClient.SignAsync` with the managed identity; the key never leaves the vault |
| `Pem` | Development and sandbox (default without `KeyVault:Uri`) | A PEM file named by `EnableBanking:Apps:N:PrivateKeyPath` (user-secrets, `~/.secrets/enablebanking/`) |

`EnableBanking:Signer` (`KeyVault` or `Pem`) overrides the default. A key that cannot be used (missing, no permission, no network rule) is `ConnectorMisconfigured` with the
reason `KEY_UNAVAILABLE`. Decision and consequences: [0006](decisions/0006-jwt-signing-in-key-vault.md).

### Connector keys

`IConnectorKeyService` (needs `KeyVault:Uri` and `Key Vault Certificates Officer`):

- `CreateKeyAsync(connectorId)`: a self-signed certificate `eb-<id>` with an RSA 2048 key, `Exportable = false`, no lifetime action, valid 36 months. Returns the **public**
  certificate (PEM) to upload to Enable Banking ("generate outside the browser and import the public certificate" is the same upload).
- `ImportPemAsync(connectorId, pemUtf8)`: imports an existing private key as non-exportable, so a connector registered with a local key keeps its certificate. The PEM is read
  through a char buffer and the buffer, the buffer of the PKCS#12 and the RSA object are wiped before the call returns. The caller must hand over a byte array (a `string`
  cannot be wiped) and must not reuse it. Below 2048 bits, a public key or anything that is not a private RSA key is refused. There is **no** "store as a secret" fallback: it would
  make the key exportable and need `Secrets Officer`.
- `DeleteAsync(keyName)`: only names `eb-...`; a key that is already gone counts as deleted. Purge protection keeps a deleted name for 90 days, which is why every connector has its own.

Without `KeyVault:Uri` every operation throws `ConnectorMisconfigured` (`KEY_VAULT_NOT_CONFIGURED`).

## Connecting a bank (S6)

The flow around the client; the code is in `Application/Commands/{Connectors,BankConnections}` and `Controllers/BankingCallbackController`.

- **Connector setup**: create (name, capacity) → key (generated in the vault, or an existing PEM imported) → the person uploads the **public** certificate in the Control Panel and registers the
  redirect URL(s) shown by `GET /api/connectors/setup` → pastes the Application ID → `ValidateConnector` calls `GET /application` signed with the connector's own key. 403 is a wrong
  application id, 401 a key that is not the uploaded certificate, a missing redirect URL is `redirect-url-not-registered`, a sandbox application is refused unless `Banking:AllowSandboxConnectors`
  (always allowed in Development). Deleting a connector revokes its sessions (`DELETE /sessions`), deletes the key and asks whether to keep or delete the imported data.
- **Connections go only through your own connector** (restricted mode reaches only accounts linked in the owner's Control Panel). The same bank for the same person through the same connector is a
  reconnection (`connection-exists`), never a second connection. Capacity is counted in accounts (`bank_connection_accounts` of the non-revoked connections).
- **`state`**: 32 random bytes (base64url); only its SHA-256 is stored (`bank_authorisations`), bound to user, tenant, connector and bank, valid 15 minutes, **single use** (`xmin` consume, saved before
  `POST /sessions`). Reused, expired, unknown or another user's state never reaches Enable Banking; another user's is burned. Exactly one `POST /sessions` per state (it is never retried).
- **Callback** `GET /banking/callback` is anonymous on purpose but only acts for the signed-in person who started the flow, and it **answers a 302 to the SPA, never data**:
  success `/banks/{id}`, failure `/banks?error=<code_with_underscores>`. With no session (the bank's app opened another browser) it redirects to `/banks/finish#state=…&code=…`: a **fragment**,
  which no server or log sees. The SPA keeps it in `sessionStorage` until the person has signed in, then `POST /api/bank-connections/complete` runs the same checks. The query string of the callback
  is never logged (request logs off, `url.query` redacted, rate limit on the path).
- **`SameSite=Lax`** is what lets the session cookie travel on that redirect: it is a top-level GET navigation from the bank's site, which Lax allows (and `Strict` would not). It is proven in
  `e2e/tests/banking.spec.ts` with a real cross-site navigation (the fake bank on `127.0.0.1`, the app on `localhost`, `Sec-Fetch-Site: cross-site`). The GET has effects by necessity; the state is its CSRF defence.
- **PSU headers** (`Psu-Ip-Address`, user agent, language) are sent only when the person acting owns the connection (they are the one at the bank's door): not for a family Owner acting on somebody else's
  connection, and never inferred or persisted. The address is `X-Azure-ClientIP` when it is a valid address and, if `Hosting:FrontDoorId` is set, only when `X-Azure-FDID` matches it; otherwise the socket's.
- **Development and tests** have no Key Vault: `LocalConnectorKeyService` keeps the key as a PEM (mode 0600) in `~/.secrets/mottainai/connectors`, or in `EnableBanking:LocalKeys:Path` (the e2e stack, which
  runs as Production). It is registered only without `KeyVault:Uri`, and start-up fails if both are set, so it can never run in Azure.

## Errors

`BankProviderException` carries only `Operation`, `HttpStatus`, `ProviderErrorCode`, `ProviderRequestId` and the bank; its message is built from those and never from the response
`message` or `detail`, which can echo bank data. The mapper reads the `error` code first and falls back to the HTTP status, because some errors have no code (observed).

| Condition | Exception | Basis |
|---|---|---|
| `EXPIRED_SESSION` | `SessionExpired` | documented code |
| `REVOKED_SESSION`, `CLOSED_SESSION` | `SessionRevoked` | documented codes |
| `SESSION_DOES_NOT_EXIST`, `WRONG_SESSION_STATUS`, `ACCESS_DENIED`, `ASPSP_ACCOUNT_NOT_ACCESSIBLE`, `ACCOUNT_DOES_NOT_EXIST`, `INVALID_ACCOUNT_ID`, `ASPSP_PSU_ACTION_REQUIRED`, `NO_ACCOUNTS_ADDED`, `EXPIRED_AUTHORIZATION_CODE`, `WRONG_AUTHORIZATION_CODE`, `ALREADY_AUTHORIZED` | `ConsentInvalid` (the code is kept) | documented codes; the grouping is ours |
| `ASPSP_RATE_LIMIT_EXCEEDED`; any 429 | `AspspRateLimited` with `RetryAfter` | documented code; the header is not documented. S7 turns it into the `rate-limited` code and a backoff of at least `Retry-After` ([sync.md](sync.md)) |
| `ASPSP_ERROR`, `ASPSP_TIMEOUT`; no code and 408 or 5xx; network error or timeout | `AspspUnavailable` | documented codes and generic |
| no code and 401 (`Wrong signature`) or 403 (wrong application id) | `ConnectorMisconfigured` | **observed in the spike** |
| `UNAUTHORIZED_ACCESS`, `UNAUTHORIZED_IP`, `REDIRECT_URI_NOT_ALLOWED`, `INVALID_HOST`, `AUTHORIZATION_NOT_PROVIDED` | `ConnectorMisconfigured` | documented codes; that `UNAUTHORIZED_ACCESS` means this is **unverified** |
| Key unusable, Key Vault refuses | `ConnectorMisconfigured` (`KEY_UNAVAILABLE`, `KEY_VAULT_FORBIDDEN`, `KEY_VAULT_NOT_CONFIGURED`) | ours |
| `PSU_HEADER_NOT_PROVIDED`, `PSU_HEADER_INVALID` | `PsuHeadersRejected` (a `ProviderError`) | documented; an S7 run stops sending the headers for the rest of the run and, being unattended from then on, counts against the daily budget ([sync.md](sync.md)) |
| `WRONG_TRANSACTIONS_PERIOD`, `WRONG_DATE_INTERVAL`, `DATE_FROM_IN_FUTURE` | `TransactionsPeriodRejected` (a `ProviderError`) | documented; the first import tries a shorter window (an incremental run fails with `period-rejected`) |
| any other code, any other status | `ProviderError` | generic |
| 2xx whose body cannot be read | `ProviderError` (`MALFORMED_RESPONSE`) | ours |
| `TransactionPaging`: a key that comes back, more than 500 pages | `ProviderError` (`REPEATED_CONTINUATION_KEY`, `TOO_MANY_PAGES`) | ours |
| the caller cancels | `OperationCanceledException`, untouched | |

The documented codes come from the reference's `ErrorCode` list; **the reference maps no code to a status**, so the table above does not either. Request id: the reference does not document a header. The
live sandbox test (2026-12-12) showed `X-Request-ID` on `GET /application` (headers are case-insensitive, so the client's `X-Request-Id` reads it), next to
`x-cloud-trace-context`; the test prints the response header names if it needs checking again.

## Retries, timeouts, pagination

- Only **GET**s are retried: 5xx, 408, network errors and attempt timeouts, up to three times, exponential backoff from two seconds with jitter. `POST /auth`, `POST /sessions` (the
  authorisation code is single-use) and `DELETE` are never retried.
- A **429** is retried only when `Retry-After` is 30 seconds or less, waiting what the bank asked. Otherwise `AspspRateLimited(RetryAfter)` is thrown at once: a bank limit can last hours.
- Timeouts: 90 seconds per attempt (some banks take a minute for a page) and five minutes for the whole call. `CancellationToken` cancels any call.
- **No circuit breaker**: one client serves every bank, so one bank failing would cut off the others.
- `continuation_key` is followed until it is null, **whatever a page contains**: the sandbox returns empty pages that still have a key. `TransactionPaging.ReadAllAsync` stops at 500 pages and
  refuses a key it has already seen. `strategy` is sent only when it is `longest`; `date_from`, `date_to` and `transaction_status` (`BOOK`, `PDNG`) as given.
- PSU headers (`Psu-Ip-Address`, `Psu-User-Agent`, `Psu-Referer`, `Psu-Accept`, `Psu-Accept-Charset`, `Psu-Accept-Encoding`, `Psu-Accept-Language`, `Psu-Geo-Location`) go only where the API takes them: details,
  balances, transactions and `DELETE /sessions`. A bank lists the ones it requires in `required_psu_headers`, and it wants all or none.

## Logging and telemetry

One line per call: operation, status, duration, bank and request id. Never the URL or query (they carry dates and continuation keys), bodies, IBANs, names, amounts, remittance text,
authorisation codes, `state` or tokens. The factory's default HttpClient logging is removed for this client because it prints URLs. OpenTelemetry already reports an outgoing URL as `...?*` (the query is dropped), and
`OutgoingQueryStringsDoNotReachTheTraces` keeps it that way. `EnableBankingLogGuardTests` runs the whole pipeline with sentinels in every field, failing calls included, and checks no log line, exception or trace tag has any.

## Bank adapters

What is specific to one bank lives in a small adapter (`IAspspAdapter`: match by name and country, `Traits`, optional `Adjust` of a mapped transaction or account from its raw JSON), never as `if`s
in the mapper. There is one: `MockAspspAdapter` (`LongestStrategyIsReliable = false`: the sandbox's `strategy=longest` answered an empty page with no key while the account held years of
transactions). Anything else the sandbox showed is a generic rule (empty pages with a key, BBAN-only accounts, label-style bank codes, an IBAN-scheme identifier that is not an IBAN), because
nothing says it is specific to a bank. **No real bank has been captured yet**, so there is no Sabadell or BBVA adapter: they come after the production run of
[spike-enable-banking.md](spike-enable-banking.md) section 4, from what the banks actually return.

## Tests

| What | Where |
|---|---|
| Mapping, with the captured fixtures and a snapshot | `tests/Mottainai.UnitTests/Infrastructure/EnableBanking/Mapping` (the snapshot is a plain file; run with `UPDATE_SNAPSHOTS=1` to rewrite it and review the diff) |
| JWT, both signers, key service, errors | `tests/Mottainai.UnitTests/Infrastructure/EnableBanking` (the Key Vault ones against fakes) |
| Contracts over WireMock, which verifies every JWT like the real API does | `tests/Mottainai.IntegrationTests/EnableBanking` (no Docker) |
| Log guard | `EnableBankingLogGuardTests` |
| Fixtures | `tests/fixtures/enablebanking/mock-aspsp` (captured, anonymised) and `synthetic` (hand-written, labelled) |

Optional, skipped unless their variables are set (both live in `tests/Mottainai.IntegrationTests/EnableBanking/Live`):

```bash
# The real sandbox: aspsps, an authorisation URL for the Mock ASPSP (not followed), GET /application, and the response header names
MOTTAINAI_EB_SANDBOX_APP_ID=<application id> MOTTAINAI_EB_SANDBOX_KEY_PATH=~/.secrets/enablebanking/<name>.pem \
  dotnet test tests/Mottainai.IntegrationTests --filter SandboxSmoke

# A real Key Vault, with your own identity: create a key (and, separately, import a PEM as one), sign, verify, delete. The vault refuses your address by default: add it for a few
# minutes (docs/infra.md section 6) and give yourself Certificates Officer and Crypto User on the vault.
MOTTAINAI_KV_TEST_URI=https://<vault>.vault.azure.net/ dotnet test tests/Mottainai.IntegrationTests --filter KeyVaultSigning
```

## Proving it in Azure (temporary)

`POST /api/admin/diagnostics/connector-key` (platform administrator, the usual CSRF layers) creates a throwaway key, signs a JWT with the real signer, verifies the signature with the
public certificate and deletes the key, and returns booleans, timings and a technical code. From the browser console of a signed-in platform administrator:

```js
const t = await (await fetch('/auth/csrf')).json();
await (await fetch('/api/admin/diagnostics/connector-key', { method: 'POST', headers: { 'X-Mottainai-Request': '1', 'X-XSRF-TOKEN': t.token } })).json();
```

Expected: `created`, `jwtSigned`, `verified` and `deleted` all `true`. If `failure` is `KEY_VAULT_FORBIDDEN` right after the deployment, the role assignment may not have
propagated yet (it can take about ten minutes): retry before debugging. `KEY_UNAVAILABLE` after a successful create means the new key is not yet usable for signing (the
diagnostic already waits about 30 seconds) or `Crypto User` is missing. The endpoint and its handler are removed in the
commit after that has been seen in Azure. Before that deployment, someone must re-run `infra/bootstrap/bootstrap.sh` ([infra.md](infra.md#10-manual-steps-everything-that-is-not-automated), step 8).
