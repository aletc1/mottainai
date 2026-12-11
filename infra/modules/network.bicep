// VNet with one subnet for the Container Apps environment and one delegated to PostgreSQL, plus the private DNS zone
// that resolves the database to its private address. There is no NAT gateway, firewall or private endpoint: none is
// needed and each would add a fixed monthly cost.

param location string
param tags object
param vnetName string

@description('Name of the private DNS zone. For a server with VNet integration it must end with postgres.database.azure.com.')
param postgresPrivateDnsZoneName string

var acaSubnetName = 'snet-aca'
var postgresSubnetName = 'snet-psql'

resource vnet 'Microsoft.Network/virtualNetworks@2024-05-01' = {
  name: vnetName
  location: location
  tags: tags
  properties: {
    addressSpace: { addressPrefixes: ['10.40.0.0/16'] }
    subnets: [
      {
        name: acaSubnetName
        properties: {
          addressPrefix: '10.40.0.0/23'
          delegations: [
            {
              name: 'container-apps'
              properties: { serviceName: 'Microsoft.App/environments' }
            }
          ]
          // Lets Key Vault accept traffic from this subnet only (its firewall denies everything else).
          serviceEndpoints: [
            { service: 'Microsoft.KeyVault', locations: ['*'] }
          ]
        }
      }
      {
        name: postgresSubnetName
        properties: {
          addressPrefix: '10.40.2.0/27'
          delegations: [
            {
              name: 'postgresql'
              properties: { serviceName: 'Microsoft.DBforPostgreSQL/flexibleServers' }
            }
          ]
        }
      }
    ]
  }
}

resource privateDnsZone 'Microsoft.Network/privateDnsZones@2024-06-01' = {
  name: postgresPrivateDnsZoneName
  location: 'global'
  tags: tags
}

resource privateDnsZoneLink 'Microsoft.Network/privateDnsZones/virtualNetworkLinks@2024-06-01' = {
  parent: privateDnsZone
  name: '${vnetName}-link'
  location: 'global'
  tags: tags
  properties: {
    registrationEnabled: false
    virtualNetwork: { id: vnet.id }
  }
}

output vnetId string = vnet.id
output acaSubnetId string = '${vnet.id}/subnets/${acaSubnetName}'
output postgresSubnetId string = '${vnet.id}/subnets/${postgresSubnetName}'
output postgresPrivateDnsZoneId string = privateDnsZone.id
