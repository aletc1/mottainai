#!/usr/bin/env bash
# One-off bootstrap, run by a person with Owner on the subscription (and, for the default group mode, rights to create Entra groups). It creates what
# must exist BEFORE the first deployment, so that CI never needs permissions on the subscription or on Entra:
#
#   1. resource providers registered (once per subscription)
#   2. the resource group (tagged)
#   3. the Entra principal that administers PostgreSQL: a group containing the person running this script (default) or,
#      with POSTGRES_ADMIN_TYPE=User, that person directly (for tenants where groups cannot be created)
#   4. the three user-assigned identities, and what the one GitHub Actions signs in as (OIDC federated credential: no
#      secret) may do: a custom "Contributor without federated credential writes" on the resource group, and a CONDITIONED
#      "Role Based Access Control Administrator" that can only hand out six roles, only to two named identities
#   5. the GitHub environment "prod" (deployments only from main) with the values the deploy workflow needs
#
# Idempotent: running it again changes nothing that already exists. It never prints a secret: there is none to print.
#
# Usage (values for the public repository come from your shell, never from a committed file):
#   OWNER_TAG="<name>" BUDGET_ALERT_EMAIL="<email>" infra/bootstrap/bootstrap.sh
# Optional: SUBSCRIPTION_ID, LOCATION (spaincentral), ENV_NAME (prod), GITHUB_REPO (aletc1/mottainai), BUDGET_AMOUNT (60).
# To run it again in group mode, pass POSTGRES_ADMIN_OBJECT_ID (printed at the end of the first run): an existing group is
# never adopted by name. POSTGRES_ADMIN_TYPE=User needs nothing else.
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
APP_IDENTITY="id-mottainai-web-${ENV_NAME}"
DBADMIN_IDENTITY="id-mottainai-dbadmin-${ENV_NAME}"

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

# ── 3. Entra principal that administers PostgreSQL ───────────────────────────────────────────────────────────────
POSTGRES_ADMIN_TYPE="${POSTGRES_ADMIN_TYPE:-Group}"
case "$POSTGRES_ADMIN_TYPE" in
  User)
    # A user instead of a group, for a tenant where groups cannot be created. Database administration is only possible from
    # inside the VNet anyway (docs/infra.md); switch to a group later by changing the three POSTGRES_ADMIN_* values.
    POSTGRES_ADMIN_OBJECT_ID="$(az ad signed-in-user show --query id --output tsv)"
    POSTGRES_ADMIN_NAME="$(az ad signed-in-user show --query userPrincipalName --output tsv)"
    ;;
  Group)
    POSTGRES_ADMIN_NAME="$GROUP_NAME"
    if [ -z "${POSTGRES_ADMIN_OBJECT_ID:-}" ]; then
      # Display names are not unique in Entra, and this group administers the database, so an existing group is never
      # adopted by name: if one is found, the script stops and shows it, and you pass its object id explicitly once you have
      # checked who owns it and who is in it. (A first run creates the group and prints its id.)
      matches="$(az ad group list --filter "displayName eq '$GROUP_NAME'" --query 'length(@)' --output tsv)"
      if [ "$matches" != "0" ]; then
        echo "An Entra group named $GROUP_NAME already exists ($matches found):" >&2
        az ad group list --filter "displayName eq '$GROUP_NAME'" --query '[].{id:id, created:createdDateTime}' --output table >&2
        echo "Check its owners and members (az ad group owner list / member list), then run again with POSTGRES_ADMIN_OBJECT_ID=<id>." >&2
        exit 1
      fi
      echo "Creating Entra group $GROUP_NAME"
      POSTGRES_ADMIN_OBJECT_ID="$(az ad group create --display-name "$GROUP_NAME" --mail-nickname "$GROUP_NAME" \
        --description "Administrators of the Mottainai PostgreSQL server" --query id --output tsv)"
      ME="$(az ad signed-in-user show --query id --output tsv)"
      az ad group owner add --group "$POSTGRES_ADMIN_OBJECT_ID" --owner-object-id "$ME"
      az ad group member add --group "$POSTGRES_ADMIN_OBJECT_ID" --member-id "$ME"
    fi
    ;;
  *)
    echo "POSTGRES_ADMIN_TYPE must be Group or User" >&2
    exit 1
    ;;
esac

# ── 4. Identities, and what CI may do ────────────────────────────────────────────────────────────────────────────
# The Bicep declares the app and dbadmin identities too (same names: it only confirms them). They are created here as well
# because the condition below names their object ids, and they do not exist until something creates them.
create_identity() { # name: creates the identity when it is missing, changes nothing otherwise
  az identity create --name "$1" --resource-group "$RESOURCE_GROUP" --location "$LOCATION" \
    --tags app=mottainai "env=$ENV_NAME" "owner=$OWNER_TAG" --output none
}
create_identity "$CI_IDENTITY"
create_identity "$APP_IDENTITY"
create_identity "$DBADMIN_IDENTITY"
CI_CLIENT_ID="$(az identity show --name "$CI_IDENTITY" --resource-group "$RESOURCE_GROUP" --query clientId --output tsv)"
CI_PRINCIPAL_ID="$(az identity show --name "$CI_IDENTITY" --resource-group "$RESOURCE_GROUP" --query principalId --output tsv)"
APP_PRINCIPAL_ID="$(az identity show --name "$APP_IDENTITY" --resource-group "$RESOURCE_GROUP" --query principalId --output tsv)"

# Federated credential: only a job of the GitHub environment "prod" can use the identity, and that environment only
# accepts main (step 5). Pull requests, forks and other branches cannot sign in.
FEDERATED_NAME="github-${ENV_NAME}-environment"
# GitHub may issue the token with the immutable, ID-based subject (repo:OWNER@ID/REPO@ID) instead of the names; the
# repository setting decides, and Azure matches the subject literally. Ask GitHub for the prefix it really uses.
SUBJECT_PREFIX="$(gh api "repos/${GITHUB_REPO}/actions/oidc/customization/sub" --jq '
  if .use_immutable_subject == true then .sub_claim_prefix else empty end' 2>/dev/null || true)"
SUBJECT_PREFIX="${SUBJECT_PREFIX:-repo:${GITHUB_REPO}}"
if [ -z "$(az identity federated-credential list --identity-name "$CI_IDENTITY" --resource-group "$RESOURCE_GROUP" \
  --query "[?name=='$FEDERATED_NAME'].name" --output tsv)" ]; then
  az identity federated-credential create --name "$FEDERATED_NAME" --identity-name "$CI_IDENTITY" \
    --resource-group "$RESOURCE_GROUP" --issuer "https://token.actions.githubusercontent.com" \
    --subject "${SUBJECT_PREFIX}:environment:${ENV_NAME}" --audiences "api://AzureADTokenExchange" --output none
fi

# Gives the CI identity a role on the resource group. With a condition, an existing assignment whose condition differs is
# replaced: otherwise running this script again after the condition changed (or after an identity was recreated and has a
# new object id) would silently keep the old, stale condition.
assign() { # role [condition]
  local role="$1" condition="${2:-}" existing_id existing_condition
  existing_id="$(az role assignment list --assignee "$CI_PRINCIPAL_ID" --scope "$RG_ID" --role "$role" --query '[0].id' --output tsv)"
  if [ -n "$existing_id" ]; then
    existing_condition="$(az role assignment list --assignee "$CI_PRINCIPAL_ID" --scope "$RG_ID" --role "$role" --query '[0].condition' --output tsv)"
    [ "$existing_condition" = "None" ] && existing_condition=""
    if [ "$existing_condition" = "$condition" ]; then
      return 0
    fi
    echo "Replacing the assignment of '$role' (its condition changed)"
    az role assignment delete --ids "$existing_id"
  fi
  if [ -n "$condition" ]; then
    az role assignment create --assignee-object-id "$CI_PRINCIPAL_ID" --assignee-principal-type ServicePrincipal \
      --role "$role" --scope "$RG_ID" --condition "$condition" --condition-version "2.0" --output none
  else
    az role assignment create --assignee-object-id "$CI_PRINCIPAL_ID" --assignee-principal-type ServicePrincipal \
      --role "$role" --scope "$RG_ID" --output none
  fi
}

# Contributor, minus the right to write or delete federated credentials. With plain Contributor a compromised pipeline
# could add a federated credential to any identity of the group (its own, or the app's) and then sign in as it from
# anywhere, for as long as it likes. The rest of Contributor's NotActions are kept as they are.
DEPLOYER_ROLE="Mottainai deployer (${RESOURCE_GROUP})"
if [ -z "$(az role definition list --name "$DEPLOYER_ROLE" --scope "$RG_ID" --query '[0].name' --output tsv)" ]; then
  role_file="$(mktemp)"
  az role definition list --name Contributor --query '[0].permissions[0].notActions' --output json |
    ROLE_NAME="$DEPLOYER_ROLE" SCOPE="$RG_ID" python3 -c '
import json, os, sys
not_actions = json.load(sys.stdin) + [
    "Microsoft.ManagedIdentity/userAssignedIdentities/federatedIdentityCredentials/write",
    "Microsoft.ManagedIdentity/userAssignedIdentities/federatedIdentityCredentials/delete",
]
print(json.dumps({
    "Name": os.environ["ROLE_NAME"],
    "IsCustom": True,
    "Description": "Contributor on the Mottainai resource group, without writing federated identity credentials.",
    "Actions": ["*"],
    "NotActions": not_actions,
    "AssignableScopes": [os.environ["SCOPE"]],
}))' >"$role_file"
  az role definition create --role-definition "@$role_file" --output none
  rm -f "$role_file"
fi
assign "$DEPLOYER_ROLE"

# The infrastructure assigns roles to its own identities, which the role above cannot do. This grants it, limited by an ABAC
# condition that ties each role to the one principal it is for (a role is never allowed for a principal it was not meant for):
#   app identity: AcrPull, Key Vault Crypto User, Key Vault Secrets User, Key Vault Certificates Officer, Monitoring Metrics Publisher
#   CI identity : AcrPush (to push its own images)
# Both writes and deletes are covered. Nothing else can be granted: no Owner, no Contributor, nobody new.
APP_ROLES="7f951dda-4ed3-4680-a7ca-43fe172d538d, 12338af0-0e69-4776-bea7-57ae8d297424, 4633458b-17de-408a-b874-0445c86b69e6, a4417e6f-fecd-4de8-b567-7b0420556985, 3913510d-42f4-4e42-8a64-420c390055eb"
PUSH_ROLE="8311e382-0749-4cb8-b61a-304f252e45ec"
pairs() { # Request|Resource: the two allowed (roles, principal) pairs
  local scope="$1"
  echo "((@${scope}[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${APP_ROLES}} AND @${scope}[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {${APP_PRINCIPAL_ID}}) OR (@${scope}[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${PUSH_ROLE}} AND @${scope}[Microsoft.Authorization/roleAssignments:PrincipalId] ForAnyOfAnyValues:GuidEquals {${CI_PRINCIPAL_ID}}))"
}
CONDITION="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR $(pairs Request)) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR $(pairs Resource))"
assign "Role Based Access Control Administrator" "$CONDITION"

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
set_secret POSTGRES_ADMIN_OBJECT_ID "$POSTGRES_ADMIN_OBJECT_ID"
set_secret POSTGRES_ADMIN_NAME "$POSTGRES_ADMIN_NAME"

gh variable set AZURE_ENV_NAME --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$ENV_NAME" >/dev/null
gh variable set AZURE_LOCATION --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$LOCATION" >/dev/null
gh variable set AZURE_RESOURCE_GROUP --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$RESOURCE_GROUP" >/dev/null
gh variable set POSTGRES_ADMIN_TYPE --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$POSTGRES_ADMIN_TYPE" >/dev/null
gh variable set BUDGET_AMOUNT --env "$ENV_NAME" --repo "$GITHUB_REPO" --body "$BUDGET_AMOUNT" >/dev/null

cat <<DONE

Bootstrap finished.
  Resource group : $RESOURCE_GROUP
  CI identity    : $CI_IDENTITY (federated with environment '$ENV_NAME' of $GITHUB_REPO, main only; custom role "$DEPLOYER_ROLE")
  PostgreSQL administrator ($POSTGRES_ADMIN_TYPE): $POSTGRES_ADMIN_NAME, object id $POSTGRES_ADMIN_OBJECT_ID

For the first deployment from your machine (docs/infra.md), set these in the azd environment:
  azd env new $ENV_NAME --subscription $SUBSCRIPTION_ID --location $LOCATION
  azd env set AZURE_RESOURCE_GROUP $RESOURCE_GROUP
  azd env set OWNER_TAG "<owner>"  BUDGET_ALERT_EMAIL "<email>"  POSTGRES_ADMIN_OBJECT_ID $POSTGRES_ADMIN_OBJECT_ID
  azd env set POSTGRES_ADMIN_NAME "$POSTGRES_ADMIN_NAME"  POSTGRES_ADMIN_TYPE $POSTGRES_ADMIN_TYPE
  azd env set CI_PRINCIPAL_ID $CI_PRINCIPAL_ID   # lets the first CI run push images without waiting for role propagation
DONE
