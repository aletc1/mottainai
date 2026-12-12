#!/bin/bash
# Creates the HMAC key that turns an IBAN into the hash used to match accounts and internal transfers (docs/decisions/0003-iban-hashing.md).
# Run it ONCE, by a person, before the first deployment that includes S3: the application refuses to start without the key.
#
# Why a script and not Bicep: Bicep would generate a new value on every deployment, and a new key changes every hash. Why through ARM:
# the vault's data plane is closed to laptops and to CI (docs/infra.md section 6), while the control plane can create the secret.
#
# The key is generated here, never printed and never stored on disk beyond a private temporary file that is deleted on exit.
# It refuses to overwrite an existing key: rotating it means re-hashing every account and transaction (the ADR explains).
#
# Verified on 2026-12-12 against the production vault: ARM can write the secret although the network ACL denies everything. If that ever fails,
# fall back (docs/infra.md) to a temporary IP rule, then
# `az keyvault secret set --vault-name <vault> --name Iban--HmacKey --value "$(openssl rand -base64 32)"`, then remove the rule.
#
# usage: KEY_VAULT_NAME=<vault> AZURE_RESOURCE_GROUP=<group> infra/keyvault/create-iban-key.sh
#   (both values: `azd env get-value KEY_VAULT_NAME`, `azd env get-value AZURE_RESOURCE_GROUP`)
set -euo pipefail

: "${KEY_VAULT_NAME:?Set KEY_VAULT_NAME}"
: "${AZURE_RESOURCE_GROUP:?Set AZURE_RESOURCE_GROUP}"
SECRET_NAME="Iban--HmacKey"

subscription="$(az account show --query id --output tsv)"
url="https://management.azure.com/subscriptions/${subscription}/resourceGroups/${AZURE_RESOURCE_GROUP}/providers/Microsoft.KeyVault/vaults/${KEY_VAULT_NAME}/secrets/${SECRET_NAME}?api-version=2024-11-01"

# Only an explicit "not found" lets the script create the key. Any other failure (expired login, 403, throttling, network) must stop it:
# reading it as "missing" would create a new version of an existing key and change every IBAN hash.
if lookup="$(az rest --method get --url "$url" --query name --output tsv 2>&1)"; then
  echo "The secret ${SECRET_NAME} already exists in ${KEY_VAULT_NAME}. Refusing to overwrite it: a new key would change every IBAN hash." >&2
  exit 1
elif ! grep -Eq 'SecretNotFound|ResourceNotFound|\(NotFound\)' <<<"$lookup"; then
  echo "Could not check whether ${SECRET_NAME} exists, so nothing was created:" >&2
  printf '%s\n' "$lookup" >&2
  exit 1
fi

umask 077
body="$(mktemp)"
trap 'rm -f "$body"' EXIT
printf '{"properties":{"contentType":"base64, 32 random bytes","value":"%s"}}' "$(openssl rand -base64 32)" >"$body"

az rest --method put --url "$url" --body "@${body}" --output none
echo "Created ${SECRET_NAME} in ${KEY_VAULT_NAME}."
