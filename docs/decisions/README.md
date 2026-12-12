# Decisions

Short records of decisions that are hard to see from the code. One file each: context, decision, consequences.

| # | Decision |
|---|---|
| [0001](0001-transaction-deduplication.md) | How a transaction is recognised again, including two identical ones on the same day |
| [0002](0002-tenancy-model.md) | How tenants are isolated, and what the isolation does not cover |
| [0003](0003-iban-hashing.md) | Masked IBAN plus keyed hash; the full IBAN is never stored |
| [0004](0004-migrations-and-database-roles.md) | Who applies migrations in Azure, as which database role, and what the application may do |
| [0005](0005-external-identity-providers.md) | Sign-in only through Google and Microsoft (OIDC, BFF): sessions, CSRF, issuer validation, invitations, platform admin |
| [0006](0006-jwt-signing-in-key-vault.md) | Enable Banking JWTs signed inside Key Vault with non-exportable keys: certificate per connector, no auto-renew, Certificates Officer |
| [0007](0007-import-execution-model.md) | The bank import runs inside `ca-web` from a queue in the database (leases, no `caj-sync`), and what is left for S7 |
