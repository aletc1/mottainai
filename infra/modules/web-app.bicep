// ca-web: the Web project (API + built SPA). azd deploys the image (it finds the app through the azd-service-name tag).
//
// No secrets: the container app has no secrets block. Everything that reaches the container is configuration that is
// harmless on its own: the database host and role name (the password is an Entra token acquired at run time through the
// managed identity), the identity's client id, the Key Vault address, the public origin, and the Application Insights connection string (the resource
// has local authentication disabled, so the key in it cannot ingest anything).

param location string
param tags object
param appName string
param environmentId string
param environmentName string
param identityId string
param identityClientId string
param identityName string
param registryLoginServer string
param postgresFqdn string
param databaseName string
param appInsightsConnectionString string

@description('Key Vault address; the app reads the IBAN HMAC key and the sign-in settings (Auth--*) from it, and wraps its Data Protection keys with a key in it, with its managed identity.')
param keyVaultUri string

@description('The public origin users reach, e.g. https://mottainai.example.org (from the azd environment, never committed). The OIDC redirect_uri and the CSRF origin check use it instead of a forwarded host. Empty until the hostname exists.')
param publicOrigin string = ''

@description('Front Door profile id. With it, the client address in X-Azure-ClientIP is trusted only on a request that carries the same X-Azure-FDID.')
param frontDoorId string = ''

@description('azd sets this to true once the app has been deployed at least once, so that re-provisioning keeps the image.')
param exists bool

@description('Custom domain to bind with a free managed certificate. Empty means the default *.azurecontainerapps.io name only.')
param customDomain string = ''

// Only to create the app before its first image exists. It listens on 8080 like the real one; it has no /api/health,
// which is why the probes are only added once the real image is deployed.
var placeholderImage = 'mcr.microsoft.com/dotnet/samples:aspnetapp'

// The image azd deployed, read in a module of its own (see fetch-container-image.bicep).
module current 'fetch-container-image.bicep' = {
  name: 'web-current-image'
  params: {
    name: appName
    exists: exists
  }
}

var image = exists ? current.outputs.containers[0].image : placeholderImage

// A failed health check must not restart the container in a loop when the database blips, so liveness is a plain TCP
// check on the port; the database-aware /api/health only governs start-up and traffic.
var probes = exists
  ? [
      {
        type: 'Startup'
        httpGet: { path: '/api/health', port: 8080 }
        initialDelaySeconds: 3
        periodSeconds: 5
        timeoutSeconds: 3
        failureThreshold: 24
      }
      {
        type: 'Readiness'
        httpGet: { path: '/api/health', port: 8080 }
        periodSeconds: 10
        timeoutSeconds: 3
        failureThreshold: 3
      }
      {
        type: 'Liveness'
        tcpSocket: { port: 8080 }
        periodSeconds: 10
        timeoutSeconds: 3
        failureThreshold: 3
      }
    ]
  : []

resource app 'Microsoft.App/containerApps@2025-01-01' = {
  name: appName
  location: location
  tags: union(tags, { 'azd-service-name': 'web' })
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identityId}': {} }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        // HTTP is redirected to HTTPS at the edge.
        allowInsecure: false
        customDomains: empty(customDomain)
          ? []
          : [
              {
                name: customDomain
                // Auto: the free managed certificate below is attached to this hostname as soon as it exists.
                bindingType: 'Auto'
              }
            ]
      }
      registries: [
        {
          server: registryLoginServer
          identity: identityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'web'
          image: image
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: concat(
            [
              { name: 'ConnectionStrings__mottainaidb', value: 'Host=${postgresFqdn};Database=${databaseName};Username=${identityName};SSL Mode=VerifyFull' }
              { name: 'AZURE_CLIENT_ID', value: identityClientId }
              { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsightsConnectionString }
              // An address, not a secret. The secret Iban--HmacKey is created once by infra/keyvault/create-iban-key.sh; the sign-in secrets (Auth--*) by infra/keyvault/set-secret.sh.
              { name: 'KeyVault__Uri', value: keyVaultUri }
            ],
            // An address, not a secret.
            empty(publicOrigin) ? [] : [{ name: 'Auth__PublicOrigin', value: publicOrigin }],
            // An identifier, not a secret.
            empty(frontDoorId) ? [] : [{ name: 'Hosting__FrontDoorId', value: frontDoorId }]
          )
          probes: probes
        }
      ]
      // Always on: the S6 import worker and the S7 scheduler run inside the app, so it must keep one replica alive to fire its schedules.
      scale: {
        minReplicas: 1
        maxReplicas: 2
        rules: [
          {
            name: 'http'
            http: { metadata: { concurrentRequests: '50' } }
          }
        ]
      }
    }
  }
}

resource environment 'Microsoft.App/managedEnvironments@2025-01-01' existing = {
  name: environmentName
}

// Free managed certificate, validated through the CNAME record. It needs the hostname to be on the app first (and the
// DNS records in place), hence the dependency.
resource certificate 'Microsoft.App/managedEnvironments/managedCertificates@2025-01-01' = if (!empty(customDomain)) {
  parent: environment
  name: 'cert-${replace(customDomain, '.', '-')}'
  location: location
  tags: tags
  properties: {
    subjectName: customDomain
    domainControlValidation: 'CNAME'
  }
  dependsOn: [app]
}

output name string = app.name
output fqdn string = app.properties.configuration.ingress.fqdn
