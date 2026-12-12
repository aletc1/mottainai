// Key Vault for the Enable Banking keys (S5/S6). RBAC mode, soft delete and purge protection.
//
// Network: a service endpoint plus a virtual network rule, not a private endpoint. Public network access stays
// Enabled because "Disabled" would also block the service endpoint, but the default action is Deny and the only allowed
// source is the Container Apps subnet, so the vault answers nobody else. Consequence: from a laptop the data plane
// (secrets and keys) is refused unless an IP rule is added by hand; the control plane (ARM) is not affected. A private
// endpoint would close the public name too, for about 8 USD/month (see docs/infra.md).

param location string
param tags object
param keyVaultName string
param acaSubnetId string
param tenantId string
param appIdentityPrincipalId string

// Built-in role definition ids. These are the only roles the app needs in S5/S6: sign JWTs with a key
// (Crypto User), wrap the Data Protection key ring (Crypto User), read secrets (Secrets User) and create, import and delete the
// connector certificates `eb-*` whose non-exportable keys sign (Certificates Officer); see docs/infra.md.
var cryptoUserRoleId = '12338af0-0e69-4776-bea7-57ae8d297424'
var certificatesOfficerRoleId = 'a4417e6f-fecd-4de8-b567-7b0420556985'
// Public id of a built-in role definition, not a secret (gitleaks reads it as an API key because of the variable name).
var secretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6' // gitleaks:allow

resource keyVault 'Microsoft.KeyVault/vaults@2024-11-01' = {
  name: keyVaultName
  location: location
  tags: tags
  properties: {
    tenantId: tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    enablePurgeProtection: true
    publicNetworkAccess: 'Enabled'
    networkAcls: {
      defaultAction: 'Deny'
      bypass: 'None'
      ipRules: []
      virtualNetworkRules: [
        { id: acaSubnetId }
      ]
    }
  }
}

// The Data Protection wrapping key `dataprotection` is NOT created here: ARM creates keys through the vault's data plane, which the network rules deny
// (ForbiddenByFirewall from the pipeline). A person creates it once with infra/keyvault/create-dataprotection-key.sh (docs/infra.md section 12). The app only
// wraps and unwraps with it (Crypto User); it cannot create or delete keys.
resource cryptoUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, appIdentityPrincipalId, cryptoUserRoleId)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', cryptoUserRoleId)
    principalId: appIdentityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource secretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, appIdentityPrincipalId, secretsUserRoleId)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', secretsUserRoleId)
    principalId: appIdentityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

// S5: the app creates one certificate (and its non-exportable key) per connector, and deletes it with the connector. Certificates Officer covers certificates
// only: it cannot read, create or delete keys or secrets on its own, and purge protection means a deleted certificate cannot be purged for 90 days.
resource certificatesOfficer 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, appIdentityPrincipalId, certificatesOfficerRoleId)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', certificatesOfficerRoleId)
    principalId: appIdentityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

output keyVaultName string = keyVault.name
output keyVaultUri string = keyVault.properties.vaultUri
