// PostgreSQL Flexible Server, private access only, Microsoft Entra authentication only.
//
//  - network.delegatedSubnetResourceId + privateDnsZoneArmResourceId: the server lives inside the VNet. With this mode
//    there is no public endpoint and no firewall: firewall rules cannot even be created (the API refuses them). The
//    "allow all Azure IPs" rule (0.0.0.0) that Aspire's default provisioning adds does not exist here.
//  - authConfig.passwordAuth Disabled: there is no password anywhere, so nothing to leak or rotate.
//  - Administrators: the owner's Entra group (or user), and the dbadmin identity used by caj-dbinit. The runtime identity of
//    the app is NOT an administrator; caj-dbinit creates its plain role.

param location string
param tags object
param serverName string
param databaseName string
param delegatedSubnetId string
param privateDnsZoneId string
param tenantId string

@description('Object id of the Entra principal that administers the server: the owner\'s group, or the owner when no group can be created.')
param adminObjectId string
param adminName string

@allowed(['Group', 'User'])
param adminType string

param dbAdminIdentityPrincipalId string
param dbAdminIdentityName string

@description('Retention of the point-in-time restore window, in days.')
@minValue(7)
@maxValue(35)
param backupRetentionDays int = 14

resource server 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: serverName
  location: location
  tags: tags
  sku: {
    name: 'Standard_B1ms'
    tier: 'Burstable'
  }
  properties: {
    version: '17'
    createMode: 'Default'
    storage: {
      storageSizeGB: 32
      autoGrow: 'Enabled'
    }
    backup: {
      backupRetentionDays: backupRetentionDays
      geoRedundantBackup: 'Disabled'
    }
    highAvailability: { mode: 'Disabled' }
    network: {
      delegatedSubnetResourceId: delegatedSubnetId
      privateDnsZoneArmResourceId: privateDnsZoneId
      publicNetworkAccess: 'Disabled'
    }
    authConfig: {
      activeDirectoryAuth: 'Enabled'
      passwordAuth: 'Disabled'
      tenantId: tenantId
    }
  }
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: server
  name: databaseName
  properties: {
    charset: 'UTF8'
    collation: 'en_US.utf8'
  }
}

// Administrators must be created one at a time: concurrent writes make the second one fail with a conflict.
resource ownerAdmin 'Microsoft.DBforPostgreSQL/flexibleServers/administrators@2024-08-01' = {
  parent: server
  name: adminObjectId
  properties: {
    principalType: adminType
    principalName: adminName
    tenantId: tenantId
  }
  dependsOn: [database]
}

resource dbAdmin 'Microsoft.DBforPostgreSQL/flexibleServers/administrators@2024-08-01' = {
  parent: server
  name: dbAdminIdentityPrincipalId
  properties: {
    principalType: 'ServicePrincipal'
    principalName: dbAdminIdentityName
    tenantId: tenantId
  }
  dependsOn: [ownerAdmin]
}

// ltree holds the category and tag trees (S8, docs/decisions/0011-ltree-hierarchies.md). Flexible Server refuses CREATE EXTENSION until the extension is
// allow-listed here; caj-dbinit then creates it (infra/dbinit/roles.sql), because the migration role has no CREATE on the database. A dynamic parameter:
// no restart. Server parameters are written one at a time, after the administrators.
resource allowedExtensions 'Microsoft.DBforPostgreSQL/flexibleServers/configurations@2024-08-01' = {
  parent: server
  name: 'azure.extensions'
  properties: {
    value: 'LTREE'
    source: 'user-override'
  }
  dependsOn: [dbAdmin]
}

output serverName string = server.name
output fqdn string = server.properties.fullyQualifiedDomainName
output databaseName string = database.name
