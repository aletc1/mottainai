// Azure Container Registry (Basic). No admin user, no anonymous pull: images are pulled with the app's managed identity
// (AcrPull) and pushed by the deployer (AcrPush).

param location string
param tags object
param registryName string
param appIdentityPrincipalId string

@description('Principals that push images: the person who runs azd locally and the GitHub Actions identity. Each gets AcrPush on this registry only.')
param pushPrincipalIds array = []

// Built-in role definition ids
var acrPullRoleId = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
var acrPushRoleId = '8311e382-0749-4cb8-b61a-304f252e45ec'

resource registry 'Microsoft.ContainerRegistry/registries@2025-04-01' = {
  name: registryName
  location: location
  tags: tags
  sku: { name: 'Basic' }
  properties: {
    adminUserEnabled: false
    anonymousPullEnabled: false
  }
}

resource appPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: registry
  name: guid(registry.id, appIdentityPrincipalId, acrPullRoleId)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleId)
    principalId: appIdentityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource push 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for principalId in pushPrincipalIds: {
    scope: registry
    name: guid(registry.id, principalId, acrPushRoleId)
    properties: {
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPushRoleId)
      principalId: principalId
    }
  }
]

output registryName string = registry.name
output loginServer string = registry.properties.loginServer
