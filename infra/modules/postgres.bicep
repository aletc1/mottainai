// PostgreSQL Flexible Server, private access only, Microsoft Entra authentication only.
//
//  - network.delegatedSubnetResourceId + privateDnsZoneArmResourceId: the server lives inside the VNet. With this mode
//    there is no public endpoint and no firewall: firewall rules cannot even be created (the API refuses them). The
//    "allow all Azure IPs" rule (0.0.0.0) that Aspire's default provisioning adds does not exist here.
//  - authConfig.passwordAuth Disabled: there is no password anywhere, so nothing to leak or rotate.
//  - Administrators: the Entra group of the owner, and the dbadmin identity used by caj-dbinit. The runtime identity of
//    the app is NOT an administrator; caj-dbinit creates its plain role.

param location string
param tags object
param serverName string
param databaseName string
param delegatedSubnetId string
param privateDnsZoneId string
param tenantId string

@description('Object id of the Entra group that administers the server (it contains the owner).')
param adminGroupObjectId string
param adminGroupName string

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
resource groupAdmin 'Microsoft.DBforPostgreSQL/flexibleServers/administrators@2024-08-01' = {
  parent: server
  name: adminGroupObjectId
  properties: {
    principalType: 'Group'
    principalName: adminGroupName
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
  dependsOn: [groupAdmin]
}

output serverName string = server.name
output fqdn string = server.properties.fullyQualifiedDomainName
output databaseName string = database.name
