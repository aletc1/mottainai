#!/usr/bin/env bash
# Publishes ca-web behind an EXISTING, shared Azure Front Door profile (Standard) on its own hostname. Run by a person with
# rights on the Front Door profile and on the Azure DNS zone; it is not part of the deployment pipeline, because those
# resources are shared and live outside the Mottainai resource group. It only ADDS resources (nothing existing is modified)
# and is idempotent: running it again changes nothing that already exists.
#
# What it creates in the profile: an endpoint, an origin group (HEAD / health probe over HTTPS), the origin (the ca-web
# address, same host header, certificate name check on), the custom domain with a managed certificate, the route (HTTP is
# redirected to HTTPS, HTTPS only to the origin, NO caching: /api must never be cached), a WAF policy (Detection, no rules,
# a place for S11 rate limiting) and the security policy that attaches it. In the DNS zone: the CNAME and the validation TXT.
#
# Do NOT add WAF rules that match /banking/callback and do NOT enable the Front Door access log on this profile: both would
# record the one-time authorisation code and the state that the bank puts in that URL's query string.
#
# Usage (names are parameters: they belong to the shared environment, not to this repository):
#   AFD_PROFILE=<profile> AFD_RESOURCE_GROUP=<its group> DNS_ZONE=<zone> DNS_RESOURCE_GROUP=<its group> \
#   HOSTNAME=<host>.<zone> ORIGIN_HOST=<ca-web fqdn> infra/frontdoor/add-site.sh
# Optional: SITE (default mottainai), WAF_POLICY (default waf<site>).
set -euo pipefail

: "${AFD_PROFILE:?}" "${AFD_RESOURCE_GROUP:?}" "${DNS_ZONE:?}" "${DNS_RESOURCE_GROUP:?}" "${HOSTNAME:?}" "${ORIGIN_HOST:?}"
SITE="${SITE:-mottainai}"
WAF_POLICY="${WAF_POLICY:-waf${SITE}}"
RECORD="${HOSTNAME%."$DNS_ZONE"}"
if [ "$RECORD" = "$HOSTNAME" ] || [ -z "$RECORD" ]; then
  echo "HOSTNAME must be a subdomain of $DNS_ZONE" >&2
  exit 1
fi
DOMAIN_NAME="$(printf '%s' "$HOSTNAME" | tr '.' '-')"
afd=(--resource-group "$AFD_RESOURCE_GROUP" --profile-name "$AFD_PROFILE")

# 1. Endpoint
az afd endpoint show "${afd[@]}" --endpoint-name "$SITE" --output none 2>/dev/null ||
  az afd endpoint create "${afd[@]}" --endpoint-name "$SITE" --enabled-state Enabled --output none
ENDPOINT_HOST="$(az afd endpoint show "${afd[@]}" --endpoint-name "$SITE" --query hostName --output tsv)"

# 2. Origin group: the probe is a HEAD on / (a static file), so it never runs the database check of /api/health.
az afd origin-group show "${afd[@]}" --origin-group-name "og-$SITE" --output none 2>/dev/null ||
  az afd origin-group create "${afd[@]}" --origin-group-name "og-$SITE" \
    --probe-request-type HEAD --probe-protocol Https --probe-path / --probe-interval-in-seconds 100 \
    --sample-size 4 --successful-samples-required 3 --additional-latency-in-milliseconds 50 --output none

# 3. Origin: the app's own address, with its own host header (the ingress routes by host) and the certificate name checked.
az afd origin show "${afd[@]}" --origin-group-name "og-$SITE" --origin-name "origin-$SITE" --output none 2>/dev/null ||
  az afd origin create "${afd[@]}" --origin-group-name "og-$SITE" --origin-name "origin-$SITE" \
    --host-name "$ORIGIN_HOST" --origin-host-header "$ORIGIN_HOST" --https-port 443 --priority 1 --weight 1000 \
    --enabled-state Enabled --enforce-certificate-name-check true --output none

# 4. Custom domain with a managed certificate
ZONE_ID="$(az network dns zone show --resource-group "$DNS_RESOURCE_GROUP" --name "$DNS_ZONE" --query id --output tsv)"
az afd custom-domain show "${afd[@]}" --custom-domain-name "$DOMAIN_NAME" --output none 2>/dev/null ||
  az afd custom-domain create "${afd[@]}" --custom-domain-name "$DOMAIN_NAME" --host-name "$HOSTNAME" \
    --certificate-type ManagedCertificate --minimum-tls-version TLS12 --azure-dns-zone "$ZONE_ID" --output none
DOMAIN_ID="$(az afd custom-domain show "${afd[@]}" --custom-domain-name "$DOMAIN_NAME" --query id --output tsv)"

# 5. DNS records: the ownership proof for the certificate and the name itself.
TOKEN="$(az afd custom-domain show "${afd[@]}" --custom-domain-name "$DOMAIN_NAME" --query validationProperties.validationToken --output tsv)"
dns=(--resource-group "$DNS_RESOURCE_GROUP" --zone-name "$DNS_ZONE")
if [ -z "$(az network dns record-set txt show "${dns[@]}" --name "_dnsauth.$RECORD" --query name --output tsv 2>/dev/null)" ]; then
  az network dns record-set txt create "${dns[@]}" --name "_dnsauth.$RECORD" --ttl 3600 --output none
  az network dns record-set txt add-record "${dns[@]}" --record-set-name "_dnsauth.$RECORD" --value "$TOKEN" --output none
fi
az network dns record-set cname set-record "${dns[@]}" --record-set-name "$RECORD" --cname "$ENDPOINT_HOST" --ttl 3600 --output none

# 6. Route. No cache configuration: Front Door does not cache without one.
az afd route show "${afd[@]}" --endpoint-name "$SITE" --route-name "route-$SITE" --output none 2>/dev/null ||
  az afd route create "${afd[@]}" --endpoint-name "$SITE" --route-name "route-$SITE" --origin-group "og-$SITE" \
    --formatted-custom-domains "[{id:$DOMAIN_ID}]" --supported-protocols Http Https --patterns-to-match "/*" \
    --forwarding-protocol HttpsOnly --https-redirect Enabled --link-to-default-domain Disabled --output none

# 7. WAF policy (Detection, no rules) and the security policy that attaches it to the domain, like the other sites.
az network front-door waf-policy show --resource-group "$AFD_RESOURCE_GROUP" --name "$WAF_POLICY" --output none 2>/dev/null ||
  az network front-door waf-policy create --resource-group "$AFD_RESOURCE_GROUP" --name "$WAF_POLICY" \
    --sku Standard_AzureFrontDoor --mode Detection --output none
WAF_ID="$(az network front-door waf-policy show --resource-group "$AFD_RESOURCE_GROUP" --name "$WAF_POLICY" --query id --output tsv)"
ENDPOINT_ID="$(az afd endpoint show "${afd[@]}" --endpoint-name "$SITE" --query id --output tsv)"
az afd security-policy show "${afd[@]}" --security-policy-name "$SITE" --output none 2>/dev/null ||
  az afd security-policy create "${afd[@]}" --security-policy-name "$SITE" --output none \
    --web-application-firewall "{associations:[{domains:[{id:$DOMAIN_ID},{id:$ENDPOINT_ID}],patterns-to-match:[/*]}],waf-policy:{id:$WAF_ID}}"

echo "Created. Endpoint $ENDPOINT_HOST; $HOSTNAME is CNAME'd to it. The managed certificate is issued once the TXT record is validated (minutes);"
echo "check with: az afd custom-domain show ${afd[*]} --custom-domain-name $DOMAIN_NAME --query '{validation:domainValidationState, deployment:deploymentStatus}'"
