#!/bin/bash
# Creates the Key Vault key `dataprotection` that wraps the ASP.NET Data Protection keys (the ones that protect the session cookie and the sign-in state).
# Run it ONCE, by a person, before the first deployment of S4. Without the key the app starts but the first sign-in fails.
#
# Why not Bicep, and why not ARM: creating (even reading) a key through ARM is a call to the vault's data plane made from Azure's own addresses, which the
# vault's network rules deny ("ForbiddenByFirewall ... bypass is set to None", seen on the first S4 deployment and from a laptop). Secrets do not have
# that problem, keys do. So this script uses the data plane directly, and for a few minutes it gives YOU two things, taking both back on exit (also if it
# fails or is interrupted): an IP rule for your public address on the vault, and the role Key Vault Crypto Officer on the vault. It needs a caller that can
# assign roles on the vault (Owner or User Access Administrator, which the person running the bootstrap has).
#
# It never touches an existing key: a new version would leave the stored Data Protection key ring unreadable.
#
# usage: KEY_VAULT_NAME=<vault> AZURE_RESOURCE_GROUP=<group> infra/keyvault/create-dataprotection-key.sh
#   (both values: `azd env get-value KEY_VAULT_NAME`, `azd env get-value AZURE_RESOURCE_GROUP`)
set -euo pipefail

: "${KEY_VAULT_NAME:?Set KEY_VAULT_NAME}"
: "${AZURE_RESOURCE_GROUP:?Set AZURE_RESOURCE_GROUP}"
KEY_NAME="dataprotection"
CRYPTO_OFFICER="14b46e9e-c2b7-41b4-b07b-48a6ebf60603" # Key Vault Crypto Officer (built-in)

me="$(az ad signed-in-user show --query id --output tsv)"
vault_id="$(az keyvault show --name "$KEY_VAULT_NAME" --resource-group "$AZURE_RESOURCE_GROUP" --query id --output tsv)"
my_ip="$(curl -fsS https://api.ipify.org)"
[[ "$my_ip" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Could not read your public address." >&2; exit 1; }

added_rule=0
added_role=0
cleanup() {
  if [ "$added_role" = 1 ]; then
    az role assignment delete --assignee "$me" --role "$CRYPTO_OFFICER" --scope "$vault_id" --output none \
      && echo "Removed the temporary Crypto Officer role." >&2 \
      || echo "WARNING: remove it by hand: az role assignment delete --assignee $me --role '$CRYPTO_OFFICER' --scope $vault_id" >&2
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
if [ "$(az role assignment list --assignee "$me" --role "$CRYPTO_OFFICER" --scope "$vault_id" --query 'length(@)' --output tsv)" = "0" ]; then
  added_role=1
  az role assignment create --assignee-object-id "$me" --assignee-principal-type User --role "$CRYPTO_OFFICER" --scope "$vault_id" --output none
fi
echo "Opened ${KEY_VAULT_NAME} to ${my_ip}/32 and granted Crypto Officer for a moment; waiting for it to apply..." >&2

for attempt in $(seq 1 20); do
  sleep 15 # the rule and the role take a little while to apply
  if out="$(az keyvault key show --vault-name "$KEY_VAULT_NAME" --name "$KEY_NAME" --query kid --output tsv 2>&1)"; then
    echo "The key ${KEY_NAME} already exists in ${KEY_VAULT_NAME}. Nothing to do." >&2
    exit 0
  elif grep -qiE "KeyNotFound|not found" <<<"$out"; then
    az keyvault key create --vault-name "$KEY_VAULT_NAME" --name "$KEY_NAME" --kty RSA --size 2048 --ops wrapKey unwrapKey --output none
    echo "Created the key ${KEY_NAME} in ${KEY_VAULT_NAME}." >&2
    exit 0
  fi
  echo "Not yet (attempt ${attempt}/20)..." >&2
done
echo "Could not reach the vault's data plane. The rule and the role are removed on exit; try again." >&2
exit 1
