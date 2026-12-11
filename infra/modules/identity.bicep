// User-assigned managed identities. Two, on purpose:
//  - app: what ca-web uses at runtime. It is NOT a PostgreSQL administrator.
//  - dbadmin: used only by caj-dbinit, which creates the app's database role. It is a PostgreSQL Entra admin.
// (A third identity, for GitHub Actions, is created by infra/bootstrap/bootstrap.sh because it must exist before the
// first deployment.)

param location string
param tags object
param appIdentityName string
param dbAdminIdentityName string

resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: appIdentityName
  location: location
  tags: tags
}

resource dbAdminIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: dbAdminIdentityName
  location: location
  tags: tags
}

output appIdentityId string = appIdentity.id
output appIdentityName string = appIdentity.name
output appIdentityClientId string = appIdentity.properties.clientId
output appIdentityPrincipalId string = appIdentity.properties.principalId
output dbAdminIdentityId string = dbAdminIdentity.id
output dbAdminIdentityName string = dbAdminIdentity.name
output dbAdminIdentityClientId string = dbAdminIdentity.properties.clientId
output dbAdminIdentityPrincipalId string = dbAdminIdentity.properties.principalId
