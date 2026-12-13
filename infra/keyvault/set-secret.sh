#!/bin/bash
# Sets (or rotates) one of the sign-in settings of the application in Key Vault: the Google and Microsoft client ids and secrets and the e-mail of the
# platform administrator (docs/infra.md section 12), and the API keys of the market data sources (INV-1). Run it by a person; the value is typed at a hidden prompt, goes through a pipe into a private temporary
# file and from there to ARM. It is never an argument (so never in `ps` or the shell history), never printed and never stored on disk beyond that file, which
# is deleted on exit.
#
# Why through ARM: the vault's data plane is closed to laptops and to CI (docs/infra.md section 6), while the control plane can write the secret
# (verified for the IBAN key by infra/keyvault/create-iban-key.sh). The application reads only secrets named Auth--*, Market--* (and Iban--*) into configuration.
#
# Names (Key Vault does not allow ':', so '--' stands for it):
#   Auth--Google--ClientId            Auth--Google--ClientSecret
#   Auth--Microsoft--ClientId         Auth--Microsoft--ClientSecret
#   Auth--PlatformAdminEmails--0      (your address; --1 for a second one)
#   Market--Finnhub--ApiKey           Market--Fmp--ApiKey           Market--OpenFigi--ApiKey
#
# Setting a secret that exists adds a new version, which is how a client secret is rotated. The application reads secrets at start-up: restart the app
# (a new revision, or `az containerapp revision restart`) for a change to take effect.
#
# usage: KEY_VAULT_NAME=<vault> AZURE_RESOURCE_GROUP=<group> infra/keyvault/set-secret.sh <name>
#   (both values: `azd env get-value KEY_VAULT_NAME`, `azd env get-value AZURE_RESOURCE_GROUP`)
set -euo pipefail

: "${KEY_VAULT_NAME:?Set KEY_VAULT_NAME}"
: "${AZURE_RESOURCE_GROUP:?Set AZURE_RESOURCE_GROUP}"
name="${1:?usage: set-secret.sh <name>, e.g. Auth--Google--ClientId}"

# Only the sign-in and market settings: this script cannot touch the IBAN key (create-iban-key.sh refuses to overwrite it on purpose) or anything else.
if ! [[ "$name" =~ ^(Auth|Market)--[A-Za-z0-9]+(--[A-Za-z0-9]+)*$ ]]; then
  echo "The name must look like Auth--Google--ClientId or Market--Finnhub--ApiKey (letters, digits and '--')." >&2
  exit 1
fi

printf 'Value for %s (typed, hidden): ' "$name" >&2
# `|| [ -n "$value" ]`: a value piped in without a final newline (pbpaste) makes read fail at end of input, which set -e would turn into a silent exit.
IFS= read -r -s value || [ -n "$value" ]
printf '\n' >&2
if [ -z "$value" ]; then
  echo "Empty value: nothing was set." >&2
  exit 1
fi

subscription="$(az account show --query id --output tsv)"
url="https://management.azure.com/subscriptions/${subscription}/resourceGroups/${AZURE_RESOURCE_GROUP}/providers/Microsoft.KeyVault/vaults/${KEY_VAULT_NAME}/secrets/${name}?api-version=2024-11-01"

umask 077
body="$(mktemp)"
trap 'rm -f "$body"' EXIT
# JSON-encode the value from the pipe, so quotes and backslashes in a secret are safe and the value is not in any argument list.
printf '%s' "$value" | python3 -c 'import json, sys; print(json.dumps({"properties": {"value": sys.stdin.read()}}))' >"$body"
unset value

az rest --method put --url "$url" --body "@${body}" --output none
echo "Set ${name} in ${KEY_VAULT_NAME}. Restart the app for it to be read." >&2
