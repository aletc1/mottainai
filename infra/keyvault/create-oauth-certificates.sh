#!/bin/bash
# Creates the Key Vault certificates `oauth-signing` and `oauth-encryption` that OpenIddict (the MCP authorisation server, S9) signs and encrypts its tokens with.
# Run it ONCE, by a person, BEFORE the first deployment that contains S9: the app refuses to start without them (the OpenIddict server runs on every request, so a
# missing certificate would otherwise break sign-in and banking too).
#
# Why a script and not Bicep: same reason as create-dataprotection-key.sh. The vault's data plane is closed to ARM and to a laptop, so for a few minutes this
# script gives YOU two things, taking both back on exit (also if it fails or is interrupted): an IP rule for your public address on the vault, and the role
# Key Vault Certificates Officer on the vault. It needs a caller that can assign roles on the vault (Owner or User Access Administrator).
#
# The private key must leave the vault (exportable): OpenIddict signs and decrypts in process. This is the one deliberate exception to "keys never leave Key Vault"
# (docs/decisions/0014). The app reads them with the roles it already has (Secrets User to download the key, Certificates Officer to list versions).
#
# It never touches an existing certificate. To ROTATE, run it with ROTATE=1: that adds a NEW VERSION of each certificate. The app loads every enabled, unexpired
# version at start-up (newest signs, older ones still validate), so restart the revision afterwards and keep the old version for at least 14 days (the refresh
# token lifetime) before disabling it. docs/infra.md has the full procedure.
#
# usage: KEY_VAULT_NAME=<vault> AZURE_RESOURCE_GROUP=<group> [ROTATE=1] infra/keyvault/create-oauth-certificates.sh
#   (both values: `azd env get-value KEY_VAULT_NAME`, `azd env get-value AZURE_RESOURCE_GROUP`)
set -euo pipefail

: "${KEY_VAULT_NAME:?Set KEY_VAULT_NAME}"
: "${AZURE_RESOURCE_GROUP:?Set AZURE_RESOURCE_GROUP}"
ROTATE="${ROTATE:-0}"
CERTIFICATES_OFFICER="a4417e6f-fecd-4de8-b567-7b0420556985" # Key Vault Certificates Officer (built-in)

me="$(az ad signed-in-user show --query id --output tsv)"
vault_id="$(az keyvault show --name "$KEY_VAULT_NAME" --resource-group "$AZURE_RESOURCE_GROUP" --query id --output tsv)"
my_ip="$(curl -fsS https://api.ipify.org)"
[[ "$my_ip" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Could not read your public address." >&2; exit 1; }

added_rule=0
added_role=0
policy_file="$(mktemp)"
cleanup() {
  rm -f "$policy_file"
  if [ "$added_role" = 1 ]; then
    az role assignment delete --assignee "$me" --role "$CERTIFICATES_OFFICER" --scope "$vault_id" --output none \
      && echo "Removed the temporary Certificates Officer role." >&2 \
      || echo "WARNING: remove it by hand: az role assignment delete --assignee $me --role '$CERTIFICATES_OFFICER' --scope $vault_id" >&2
  fi
  if [ "$added_rule" = 1 ]; then
    az keyvault network-rule remove --name "$KEY_VAULT_NAME" --ip-address "${my_ip}/32" --output none \
      && echo "Removed the temporary rule for ${my_ip}." >&2 \
      || echo "WARNING: remove it by hand: az keyvault network-rule remove -n ${KEY_VAULT_NAME} --ip-address ${my_ip}/32" >&2
  fi
}
trap cleanup EXIT

if [ "$(az keyvault network-rule list --name "$KEY_VAULT_NAME" --query "ipRules[?value=='${my_ip}/32'] | length(@)" --output tsv)" = "0" ]; then
  added_rule=1
  az keyvault network-rule add --name "$KEY_VAULT_NAME" --ip-address "${my_ip}/32" --output none
fi
if [ "$(az role assignment list --assignee "$me" --role "$CERTIFICATES_OFFICER" --scope "$vault_id" --query 'length(@)' --output tsv)" = "0" ]; then
  added_role=1
  az role assignment create --assignee-object-id "$me" --assignee-principal-type User --role "$CERTIFICATES_OFFICER" --scope "$vault_id" --output none
fi
echo "Opened ${KEY_VAULT_NAME} to ${my_ip}/32 and granted Certificates Officer for a moment; waiting for it to apply..." >&2

# name -> key usage. Self-signed on purpose: only this app ever reads them, nobody validates the chain.
create() {
  local name="$1" usage="$2"
  cat >"$policy_file" <<JSON
{
  "issuerParameters": { "name": "Self" },
  "keyProperties": { "exportable": true, "keyType": "RSA", "keySize": 2048, "reuseKey": false },
  "secretProperties": { "contentType": "application/x-pkcs12" },
  "x509CertificateProperties": { "subject": "CN=mottainai-${name}", "keyUsage": ["${usage}"], "validityInMonths": 24 }
}
JSON
  az keyvault certificate create --vault-name "$KEY_VAULT_NAME" --name "$name" --policy "@${policy_file}" --output none
  echo "Created a version of ${name} in ${KEY_VAULT_NAME}." >&2
}

ensure() {
  local name="$1" usage="$2" out
  for attempt in $(seq 1 20); do
    sleep 15 # the rule and the role take a little while to apply
    if out="$(az keyvault certificate show --vault-name "$KEY_VAULT_NAME" --name "$name" --query id --output tsv 2>&1)"; then
      if [ "$ROTATE" = 1 ]; then
        create "$name" "$usage"
      else
        echo "The certificate ${name} already exists in ${KEY_VAULT_NAME}. Nothing to do (ROTATE=1 adds a new version)." >&2
      fi
      return 0
    elif grep -qiE "CertificateNotFound|not found" <<<"$out"; then
      create "$name" "$usage"
      return 0
    fi
    echo "Not yet (attempt ${attempt}/20)..." >&2
  done
  echo "Could not reach the vault's data plane. The rule and the role are removed on exit; try again." >&2
  return 1
}

ensure oauth-signing digitalSignature
ensure oauth-encryption keyEncipherment
