#!/usr/bin/env bash
# One-off bootstrap, run by a person with Owner on the subscription (and rights to create Entra groups). It creates what
# must exist BEFORE the first deployment, so that CI never needs permissions on the subscription or on Entra:
#
#   1. resource providers registered (once per subscription)
#   2. the resource group (tagged)
#   3. the Entra group that administers PostgreSQL, containing the person running this script
#   4. the identity GitHub Actions signs in as (user-assigned managed identity + OIDC federated credential: no secret)
#      with Contributor on the resource group and a CONDITIONED "Role Based Access Control Administrator" that can only
#      hand out the five roles the infrastructure assigns
#   5. the GitHub environment "prod" (deployments only from main) with the values the deploy workflow needs
#
# Idempotent: running it again changes nothing that already exists. It never prints a secret: there is none to print.
#
# Usage (values for the public repository come from your shell, never from a committed file):
#   OWNER_TAG="<name>" BUDGET_ALERT_EMAIL="<email>" infra/bootstrap/bootstrap.sh
# Optional: SUBSCRIPTION_ID, LOCATION (spaincentral), ENV_NAME (prod), GITHUB_REPO (aletc1/mottainai),
#           POSTGRES_ADMIN_GROUP_OBJECT_ID (skip creating the group; use an existing one), BUDGET_AMOUNT (60).
set -euo pipefail

: "${OWNER_TAG:?Set OWNER_TAG (value of the 'owner' tag on every resource)}"
: "${BUDGET_ALERT_EMAIL:?Set BUDGET_ALERT_EMAIL (where budget alerts are sent)}"

SUBSCRIPTION_ID="${SUBSCRIPTION_ID:-$(az account show --query id --output tsv)}"
LOCATION="${LOCATION:-spaincentral}"
ENV_NAME="${ENV_NAME:-prod}"
GITHUB_REPO="${GITHUB_REPO:-aletc1/mottainai}"
BUDGET_AMOUNT="${BUDGET_AMOUNT:-60}"
GROUP_NAME="grp-mottainai-pg-admins"
RESOURCE_GROUP="rg-mottainai-${ENV_NAME}"
CI_IDENTITY="id-mottainai-github-${ENV_NAME}"

az account set --subscription "$SUBSCRIPTION_ID"
TENANT_ID="$(az account show --query tenantId --output tsv)"
echo "Subscription $SUBSCRIPTION_ID, location $LOCATION, resource group $RESOURCE_GROUP"

# ── 1. Resource providers ────────────────────────────────────────────────────────────────────────────────────────
for provider in Microsoft.App Microsoft.DBforPostgreSQL Microsoft.ContainerRegistry Microsoft.KeyVault \
  Microsoft.OperationalInsights Microsoft.Insights Microsoft.ManagedIdentity Microsoft.Network Microsoft.Consumption; do
  state="$(az provider show --namespace "$provider" --query registrationState --output tsv)"
  if [ "$state" != "Registered" ]; then
    echo "Registering $provider"
    az provider register --namespace "$provider" --wait --output none
  fi
done

# ── 2. Resource group ────────────────────────────────────────────────────────────────────────────────────────────
az group create --name "$RESOURCE_GROUP" --location "$LOCATION" \
  --tags app=mottainai "env=$ENV_NAME" "owner=$OWNER_TAG" --output none
RG_ID="$(az group show --name "$RESOURCE_GROUP" --query id --output tsv)"

# ── 3. Entra group that administers PostgreSQL ───────────────────────────────────────────────────────────────────
if [ -z "${POSTGRES_ADMIN_GROUP_OBJECT_ID:-}" ]; then
  POSTGRES_ADMIN_GROUP_OBJECT_ID="$(az ad group list --display-name "$GROUP_NAME" --query '[0].id' --output tsv)"
  if [ -z "$POSTGRES_ADMIN_GROUP_OBJECT_ID" ]; then
    echo "Creating Entra group $GROUP_NAME"
    POSTGRES_ADMIN_GROUP_OBJECT_ID="$(az ad group create --display-name "$GROUP_NAME" --mail-nickname "$GROUP_NAME" \
      --description "Administrators of the Mottainai PostgreSQL server" --query id --output tsv)"
  fi
  ME="$(az ad signed-in-user show --query id --output tsv)"
  if [ "$(az ad group member check --group "$POSTGRES_ADMIN_GROUP_OBJECT_ID" --member-id "$ME" --query value --output tsv)" != "true" ]; then
    az ad group member add --group "$POSTGRES_ADMIN_GROUP_OBJECT_ID" --member-id "$ME"
  fi
fi

# ── 4. Identity for GitHub Actions (OIDC, no client secret) ──────────────────────────────────────────────────────
az identity create --name "$CI_IDENTITY" --resource-group "$RESOURCE_GROUP" --location "$LOCATION" \
  --tags app=mottainai "env=$ENV_NAME" "owner=$OWNER_TAG" --output none
CI_CLIENT_ID="$(az identity show --name "$CI_IDENTITY" --resource-group "$RESOURCE_GROUP" --query clientId --output tsv)"
CI_PRINCIPAL_ID="$(az identity show --name "$CI_IDENTITY" --resource-group "$RESOURCE_GROUP" --query principalId --output tsv)"

# Only a job that runs in the GitHub environment "prod" can use it, and that environment only accepts main
# (see step 5). Pull requests, forks and other branches cannot sign in.
FEDERATED_NAME="github-${ENV_NAME}-environment"
if [ -z "$(az identity federated-credential list --identity-name "$CI_IDENTITY" --resource-group "$RESOURCE_GROUP" \
  --query "[?name=='$FEDERATED_NAME'].name" --output tsv)" ]; then
  az identity federated-credential create --name "$FEDERATED_NAME" --identity-name "$CI_IDENTITY" \
    --resource-group "$RESOURCE_GROUP" --issuer "https://token.actions.githubusercontent.com" \
    --subject "repo:${GITHUB_REPO}:environment:${ENV_NAME}" --audiences "api://AzureADTokenExchange" --output none
fi

# Contributor creates and updates the resources of this group (and nothing outside it).
assign() { # role, optional extra az arguments
  local role="$1"
  shift
  if [ -z "$(az role assignment list --assignee "$CI_PRINCIPAL_ID" --scope "$RG_ID" --role "$role" --query '[0].id' --output tsv)" ]; then
    az role assignment create --assignee-object-id "$CI_PRINCIPAL_ID" --assignee-principal-type ServicePrincipal \
      --role "$role" --scope "$RG_ID" "$@" --output none
  fi
}
assign "Contributor"

# The infrastructure assigns roles to its own identities, which Contributor cannot do. This grants it, limited by an ABAC
# condition to exactly the roles the Bicep uses: AcrPull, AcrPush, Key Vault Crypto User, Key Vault Secrets User and
# Monitoring Metrics Publisher. It cannot grant Owner, Contributor, User Access Administrator or anything else.
ALLOWED_ROLES="7f951dda-4ed3-4680-a7ca-43fe172d538d, 8311e382-0749-4cb8-b61a-304f252e45ec, 12338af0-0e69-4776-bea7-57ae8d297424, 4633458b-17de-408a-b874-0445c86b69e6, 3913510d-42f4-4e42-8a64-420c390055eb"
CONDITION="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${ALLOWED_ROLES}})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${ALLOWED_ROLES}}))"
assign "Role Based Access Control Administrator" --condition "$CONDITION" --condition-version "2.0"

# ── 5. GitHub environment "prod" ─────────────────────────────────────────────────────────────────────────────────
# Deployments only from main. The values below are stored as environment SECRETS although none of them is a credential:
# the repository is public and this way its logs mask them.
gh api --method PUT "repos/${GITHUB_REPO}/environments/${ENV_NAME}" \
  --field 'deployment_branch_policy[protected_branches]=false' \
  --field 'deployment_branch_policy[custom_branch_policies]=true' --silent
if ! gh api "repos/${GITHUB_REPO}/environments/${ENV_NAME}/deployment-branch-policies" --jq '.branch_policies[].name' | grep -qx main; then
  gh api --method POST "repos/${GITHUB_REPO}/environments/${ENV_NAME}/deployment-branch-policies" --field name=main --silent
fi

set_secret() { printf '%s' "$2" | gh secret set "$1" --env "$ENV_NAME" --repo "$GITHUB_REPO" >/dev/null; }
set_secret AZURE_CLIENT_ID "$CI_CLIENT_ID"
set_secret AZURE_TENANT_ID "$TENANT_ID"
set_secret AZURE_SUBSCRIPTION_ID "$SUBSCRIPTION_ID"
set_secret AZURE_PRINCIPAL_ID "$CI_PRINCIPAL_ID"
set_secret OWNER_TAG "$OWNER_TAG"
set_secret BUDGET_ALERT_EMAIL "$BUDGET_ALERT_EMAIL"
set_secret POSTGRES_ADMIN_GROUP_OBJECT_ID "$POSTGRES_ADMIN_GROUP_OBJECT_ID"

gh variable set AZURE_ENV_NAME --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$ENV_NAME" >/dev/null
gh variable set AZURE_LOCATION --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$LOCATION" >/dev/null
gh variable set AZURE_RESOURCE_GROUP --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$RESOURCE_GROUP" >/dev/null
gh variable set BUDGET_AMOUNT --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$BUDGET_AMOUNT" >/dev/null

cat <<DONE

Bootstrap finished.
  Resource group : $RESOURCE_GROUP
  CI identity    : $CI_IDENTITY (federated with environment '$ENV_NAME' of $GITHUB_REPO, main only)
  PostgreSQL admins group object id: $POSTGRES_ADMIN_GROUP_OBJECT_ID

For the first deployment from your machine (docs/infra.md), set these in the azd environment:
  azd env new $ENV_NAME --subscription $SUBSCRIPTION_ID --location $LOCATION
  azd env set AZURE_RESOURCE_GROUP $RESOURCE_GROUP
  azd env set OWNER_TAG "<owner>"  BUDGET_ALERT_EMAIL "<email>"  POSTGRES_ADMIN_GROUP_OBJECT_ID $POSTGRES_ADMIN_GROUP_OBJECT_ID
DONE
