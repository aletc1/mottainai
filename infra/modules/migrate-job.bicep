// caj-migrate: manual-trigger job that applies the EF Core migrations (docs/decisions/0004-migrations-and-database-roles.md). The
// database is private, so this has to run inside the VNet; the pipeline runs it between publishing the image and deploying it.
//
// It runs the application image itself (`dotnet Mottainai.Web.dll migrate`), because only the application code knows how to turn a
// Microsoft Entra token into the database password. The image is replaced by the pipeline on every run (`az containerapp job update
// --image`), so the one in this template is only a placeholder that lets the job exist before the first deployment.
//
// Two identities, and no new role: the dbadmin identity connects to PostgreSQL (and does SET ROLE mottainai_owner, so the tables belong to
// the owner role), and the application identity pulls the image from the registry (it already has AcrPull).

param location string
param tags object
param jobName string
param environmentId string
param dbAdminIdentityId string
param dbAdminIdentityName string
param dbAdminIdentityClientId string
param appIdentityId string
param registryLoginServer string
param postgresFqdn string
param databaseName string

var placeholderImage = 'mcr.microsoft.com/dotnet/samples:aspnetapp'

resource job 'Microsoft.App/jobs@2025-01-01' = {
  name: jobName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${dbAdminIdentityId}': {}
      '${appIdentityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 600
      replicaRetryLimit: 0
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      registries: [
        {
          server: registryLoginServer
          identity: appIdentityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'migrate'
          image: placeholderImage
          // The runtime image has no shell: exec form.
          command: ['dotnet', 'Mottainai.Web.dll']
          args: ['migrate']
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            { name: 'ConnectionStrings__mottainaidb', value: 'Host=${postgresFqdn};Database=${databaseName};Username=${dbAdminIdentityName};SSL Mode=VerifyFull' }
            // Which of the two identities the Azure SDK uses for the database token.
            { name: 'AZURE_CLIENT_ID', value: dbAdminIdentityClientId }
            { name: 'Migrations__Role', value: 'mottainai_owner' }
          ]
        }
      ]
    }
  }
}

output name string = job.name
