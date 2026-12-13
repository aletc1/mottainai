# 0006 · Enable Banking JWTs signed inside Key Vault with non-exportable keys

**Status:** accepted (S5)

## Context

Every Enable Banking call carries a JWT signed (RS256) with the private key of a connector, whose public certificate was uploaded to Enable Banking. That key is the
credential for a family's bank data: whoever holds it can read every account of the connector. It must not be in the repository, the database, a log, the browser or the
container's environment (invariants 8 and 12), and a compromised application should not be able to carry it away.

## Decision

- **The private key never leaves Key Vault.** A connector's key is a Key Vault *certificate* (`eb-<connector id>`, self-signed, RSA 2048, `Exportable = false`). The app
  asks the vault to sign the SHA-256 digest of the JWT (`CryptographyClient.SignAsync`, managed identity) and gets the signature back. Only the public certificate is returned to
  the caller, to upload to Enable Banking. "Non-exportable" is enforced by the vault: even the app, with every role it has, cannot read the key.
- **A certificate, not a bare key**, because Enable Banking takes a certificate and Key Vault creates a non-exportable key *with* a self-signed certificate in one call; the
  certificate's key has the same name and is signed with through `/keys/<name>`.
- **An existing key is imported, not stored as a secret** (`ImportPemAsync`): the PEM becomes a non-exportable certificate key and is wiped from memory. The alternative, a secret,
  would keep the key readable by `Secrets User` and would need `Secrets Officer`. A connector registered with a local key therefore needs no new registration in Enable Banking.
- **No lifetime action on the certificate.** An automatic renewal would create a new key version; Enable Banking only knows the certificate that was uploaded and would reject
  the JWTs. Renewal, if ever needed, is a deliberate re-upload (S11 runbook).
- **One certificate per connector, never reused.** Purge protection keeps a deleted name for 90 days, and names are `eb-` plus the connector id.
- **Two signers behind `IJwtSigner`**: `KeyVaultJwtSigner` in Azure and `PemJwtSigner` for development and the sandbox (a local PEM from user-secrets). The default follows
  `KeyVault:Uri`. The JWT lives one hour and is cached until five minutes before it expires, so the vault is called about once an hour per connector.
- **Roles.** The app identity gets `Key Vault Certificates Officer` (create, import and delete certificates) next to the `Crypto User` it already had (sign). The Bicep, the
  conditioned role-assignment rights of the CI identity (`bootstrap.sh`) and `docs/infra.md` change together.

## Consequences

- **One more role, and a manual step.** Certificates Officer covers certificates only, but it can delete a connector's certificate: a compromised app could break signing (not steal the
  key). `bootstrap.sh` must be re-run by a person *before* the deployment that adds the assignment, or the CI identity is refused.
- **A bad day at the vault is a bad day for sync.** Signing needs the vault; the one-hour cache absorbs short outages. Nothing is signed locally as a fallback, on purpose.
- **Backups.** Certificates Officer can back a certificate up; the backup of a non-exportable key can only be restored into a vault of the same subscription and geography, so it is not a way out.
- **Local development is unchanged** (a PEM in `~/.secrets/enablebanking/`), and so is the real-bank run of the spike.
- **A diagnostic proved it in Azure** (`POST /api/admin/diagnostics/connector-key`: create, sign, verify with the public certificate, delete). It was temporary and was removed in S11, after a real bank import had signed with a Key Vault key in production.
  removed once it has been seen to pass.
