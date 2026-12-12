# 0003 · IBAN: masked form plus keyed hash

**Status:** accepted (S3)

## Context

Internal transfers (B2) and "the same account connected twice" need to compare IBANs, but a full IBAN is financial data that must not sit in the
database, logs or telemetry. The raw bank payload is also kept (as `jsonb`) so history can be re-classified, and that payload contains IBANs.

## Decision

- Store the **masked form** (`ES12 **** **** **** 1234`; always three groups, so the length is not revealed) for display, and an **HMAC-SHA256**
  of the normalised IBAN (letters and digits only, upper-case) for matching. Value objects `MaskedIban` and `IbanHash`; `IIbanHasher` hashes.
- The key is `Iban:HmacKey` (base64, at least 32 bytes). Locally a throwaway value in `appsettings.Development.json` (allowed by invariant 8); in
  Azure the Key Vault secret `Iban--HmacKey`, read with the application's managed identity (`Secrets User`, no new role) through a configuration
  provider restricted to that prefix. A missing or weak key **stops the application at start-up** (it must never hash with nothing). The `migrate`
  verb does not need it.
- **`raw` is stored with every IBAN masked** (`RawPayloadSanitizer`): properties whose name contains `iban`, the `identification` of an object whose
  `scheme_name` is IBAN, and IBAN-shaped text anywhere (any letter case; space, hyphen, dot or no-break space separators; no word boundaries). Text
  matches are replaced by the first four characters and a fixed mask, because the matcher can swallow a short word that follows. The plain-text
  columns (`description`, `counterparty_name`) go through the same masking (`MaskIbansInText`). Hashes are computed **at ingest**, from the
  unmasked value, so re-classification never needs the original IBAN.
- A test saves a full IBAN in every place it can appear and dumps every column of every table: the digits are nowhere.

## Consequences

- **Creating the key is a one-time manual step** (`infra/keyvault/create-iban-key.sh`, through ARM, never overwriting). The vault's data plane is closed to
  laptops and CI, and Bicep would generate a new value on every deployment. Run it before the first deployment that includes S3.
- **Never rotate casually.** A new key changes every hash, so every account and transaction would have to be re-hashed from the original IBANs, which
  are not stored. If rotation is ever needed, it is an S11 runbook item with a re-ingest plan.
- The sanitiser is deliberately aggressive: over-masking free text is harmless, missing an IBAN is not.
