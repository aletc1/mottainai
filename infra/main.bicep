// Mottainai production infrastructure: one resource group, one environment ("prod").
// Deployed by azd (azure.yaml) at resource-group scope; the group itself is created once by infra/bootstrap/bootstrap.sh,
// so that CI never needs permissions on the subscription. See docs/infra.md for the design and the manual steps.

targetScope = 'resourceGroup'

@description('azd environment name; used in resource names and the env tag.')
@minLength(2)
@maxLength(10)
param environmentName string

param location string = resourceGroup().location

@description('Tag "owner" on every resource. Comes from the azd environment: it is a person and the repository is public.')
param ownerTag string

@description('Principal that runs azd (AZURE_PRINCIPAL_ID). Gets AcrPush on the registry so it can push the image.')
param principalId string = ''

@description('Principal of the GitHub Actions identity, so that the first CI deployment can push without waiting for its own role assignment to propagate. Optional.')
param ciPrincipalId string = ''

@description('Object id of the Microsoft Entra principal that administers PostgreSQL: a group (preferred) or, when the tenant does not let you create one, a user.')
param postgresAdminObjectId string

@description('Display name of a group, or user principal name of a user.')
param postgresAdminName string = 'grp-mottainai-pg-admins'

@allowed(['Group', 'User'])
param postgresAdminType string = 'Group'

@description('Monthly budget, in the billing currency. Text because azd substitutes environment variables as strings.')
param budgetAmount string = '60'

@description('Where the budget alerts go. From the azd environment, never committed.')
param budgetAlertEmail string

@description('Hostname to bind with a managed certificate, e.g. a subdomain. Empty until its DNS records exist.')
param customDomain string = ''

@description('Hostname users reach (through the shared Front Door), without scheme. It becomes the public origin of the sign-in redirect. Empty until it exists.')
param publicHostname string = ''

@description('The id of the Front Door profile that fronts the public hostname (the X-Azure-FDID header). An identifier, not a secret; empty trusts X-Azure-ClientIP as sent.')
param frontDoorId string = ''

@description('azd sets it to true after the first deploy so that re-provisioning keeps the deployed image.')
param webAppExists bool = false

var tags = {
  app: 'mottainai'
  env: environmentName
  owner: ownerTag
  'azd-env-name': environmentName
}

// Short, stable, per-resource-group suffix for the names that must be globally unique.
var suffix = take(uniqueString(subscription().id, resourceGroup().id), 6)

var names = {
  workspace: 'log-mottainai-${environmentName}'
  appInsights: 'appi-mottainai-${environmentName}'
  vnet: 'vnet-mottainai-${environmentName}'
  postgres: 'psql-mottainai-${environmentName}-${suffix}'
  registry: 'crmottainai${environmentName}${suffix}'
  keyVault: 'kv-mottainai-${suffix}'
  environment: 'cae-mottainai-${environmentName}'
  web: 'ca-web'
  dbinitJob: 'caj-dbinit'
  migrateJob: 'caj-migrate'
  appIdentity: 'id-mottainai-web-${environmentName}'
  dbAdminIdentity: 'id-mottainai-dbadmin-${environmentName}'
  budget: 'budget-mottainai-${environmentName}'
}

// union() also removes the duplicate when the person running azd is the CI identity itself.
var pushPrincipalIds = union(empty(principalId) ? [] : [principalId], empty(ciPrincipalId) ? [] : [ciPrincipalId])

var databaseName = 'mottainaidb'
var tenantId = tenant().tenantId

module identity 'modules/identity.bicep' = {
  name: 'identity'
  params: {
    location: location
    tags: tags
    appIdentityName: names.appIdentity
    dbAdminIdentityName: names.dbAdminIdentity
  }
}

module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring'
  params: {
    location: location
    tags: tags
    workspaceName: names.workspace
    appInsightsName: names.appInsights
    appIdentityPrincipalId: identity.outputs.appIdentityPrincipalId
  }
}

module network 'modules/network.bicep' = {
  name: 'network'
  params: {
    location: location
    tags: tags
    vnetName: names.vnet
    postgresPrivateDnsZoneName: '${names.postgres}.private.postgres.database.azure.com'
  }
}

module registry 'modules/registry.bicep' = {
  name: 'registry'
  params: {
    location: location
    tags: tags
    registryName: names.registry
    appIdentityPrincipalId: identity.outputs.appIdentityPrincipalId
    pushPrincipalIds: pushPrincipalIds
  }
}

module keyVault 'modules/keyvault.bicep' = {
  name: 'keyvault'
  params: {
    location: location
    tags: tags
    keyVaultName: names.keyVault
    acaSubnetId: network.outputs.acaSubnetId
    tenantId: tenantId
    appIdentityPrincipalId: identity.outputs.appIdentityPrincipalId
  }
}

module postgres 'modules/postgres.bicep' = {
  name: 'postgres'
  params: {
    location: location
    tags: tags
    serverName: names.postgres
    databaseName: databaseName
    delegatedSubnetId: network.outputs.postgresSubnetId
    privateDnsZoneId: network.outputs.postgresPrivateDnsZoneId
    tenantId: tenantId
    adminObjectId: postgresAdminObjectId
    adminName: postgresAdminName
    adminType: postgresAdminType
    dbAdminIdentityPrincipalId: identity.outputs.dbAdminIdentityPrincipalId
    dbAdminIdentityName: identity.outputs.dbAdminIdentityName
  }
}

module containerAppsEnvironment 'modules/containerapps-env.bicep' = {
  name: 'containerapps-env'
  params: {
    location: location
    tags: tags
    environmentName: names.environment
    acaSubnetId: network.outputs.acaSubnetId
    workspaceId: monitoring.outputs.workspaceId
  }
}

module web 'modules/web-app.bicep' = {
  name: 'web-app'
  params: {
    location: location
    tags: tags
    appName: names.web
    environmentId: containerAppsEnvironment.outputs.environmentId
    environmentName: containerAppsEnvironment.outputs.environmentName
    identityId: identity.outputs.appIdentityId
    identityClientId: identity.outputs.appIdentityClientId
    identityName: identity.outputs.appIdentityName
    registryLoginServer: registry.outputs.loginServer
    postgresFqdn: postgres.outputs.fqdn
    databaseName: postgres.outputs.databaseName
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    keyVaultUri: keyVault.outputs.keyVaultUri
    publicOrigin: empty(publicHostname) ? '' : 'https://${publicHostname}'
    frontDoorId: frontDoorId
    exists: webAppExists
    customDomain: customDomain
  }
}

module dbinit 'modules/dbinit-job.bicep' = {
  name: 'dbinit-job'
  params: {
    location: location
    tags: tags
    jobName: names.dbinitJob
    environmentId: containerAppsEnvironment.outputs.environmentId
    dbAdminIdentityId: identity.outputs.dbAdminIdentityId
    dbAdminIdentityName: identity.outputs.dbAdminIdentityName
    dbAdminIdentityClientId: identity.outputs.dbAdminIdentityClientId
    appRoleName: identity.outputs.appIdentityName
    appIdentityObjectId: identity.outputs.appIdentityPrincipalId
    postgresFqdn: postgres.outputs.fqdn
    databaseName: postgres.outputs.databaseName
  }
}

module migrate 'modules/migrate-job.bicep' = {
  name: 'migrate-job'
  params: {
    location: location
    tags: tags
    jobName: names.migrateJob
    environmentId: containerAppsEnvironment.outputs.environmentId
    dbAdminIdentityId: identity.outputs.dbAdminIdentityId
    dbAdminIdentityName: identity.outputs.dbAdminIdentityName
    dbAdminIdentityClientId: identity.outputs.dbAdminIdentityClientId
    appIdentityId: identity.outputs.appIdentityId
    registryLoginServer: registry.outputs.loginServer
    postgresFqdn: postgres.outputs.fqdn
    databaseName: postgres.outputs.databaseName
  }
}

module budget 'modules/budget.bicep' = {
  name: 'budget'
  params: {
    budgetName: names.budget
    amount: int(budgetAmount)
    contactEmail: budgetAlertEmail
  }
}

// Outputs become azd environment values (and the inputs of the hooks and of the deploy workflow).
output AZURE_CONTAINER_REGISTRY_ENDPOINT string = registry.outputs.loginServer
output AZURE_CONTAINER_REGISTRY_NAME string = registry.outputs.registryName
output WEB_APP_NAME string = web.outputs.name
output WEB_FQDN string = web.outputs.fqdn
output CUSTOM_DOMAIN_VERIFICATION_ID string = containerAppsEnvironment.outputs.customDomainVerificationId
output DBINIT_JOB_NAME string = dbinit.outputs.name
output MIGRATE_JOB_NAME string = migrate.outputs.name
output POSTGRES_SERVER_NAME string = postgres.outputs.serverName
output POSTGRES_FQDN string = postgres.outputs.fqdn
output KEY_VAULT_NAME string = keyVault.outputs.keyVaultName
