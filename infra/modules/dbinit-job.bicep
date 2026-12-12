// caj-dbinit: manual-trigger job that creates the app's PostgreSQL role and the database group roles (see infra/dbinit/dbinit.sh and
// roles.sql). It runs inside the VNet as the dbadmin identity. azd starts it after every provision; it is idempotent.

param location string
param tags object
param jobName string
param environmentId string
param dbAdminIdentityId string
param dbAdminIdentityName string
param dbAdminIdentityClientId string
param appRoleName string
param appIdentityObjectId string
param postgresFqdn string
param databaseName string

// Pinned by digest (multi-arch index of postgres:17-alpine) so the image cannot change under us. It only provides psql.
var image = 'docker.io/library/postgres:17-alpine@sha256:69bacad2d537e24ac7f3e54cf875c3f0c2e8a985a40db3f63d27ab777748cd67'

resource job 'Microsoft.App/jobs@2025-01-01' = {
  name: jobName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${dbAdminIdentityId}': {} }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 300
      replicaRetryLimit: 0
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
    }
    template: {
      containers: [
        {
          name: 'dbinit'
          image: image
          command: ['/bin/sh', '-c']
          args: [loadTextContent('../dbinit/dbinit.sh')]
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            { name: 'PGHOST', value: postgresFqdn }
            { name: 'DBADMIN_NAME', value: dbAdminIdentityName }
            { name: 'DBADMIN_CLIENT_ID', value: dbAdminIdentityClientId }
            { name: 'APP_ROLE_NAME', value: appRoleName }
            { name: 'APP_OBJECT_ID', value: appIdentityObjectId }
            { name: 'DATABASE_NAME', value: databaseName }
            // Role definitions, not secrets. The same file is run by the integration tests.
            { name: 'ROLES_SQL', value: loadTextContent('../dbinit/roles.sql') }
          ]
        }
      ]
    }
  }
}

output name string = job.name
