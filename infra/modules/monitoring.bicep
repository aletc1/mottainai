// Log Analytics workspace and Application Insights (workspace-based).

param location string
param tags object
param workspaceName string
param appInsightsName string
param appIdentityPrincipalId string

// Built-in role "Monitoring Metrics Publisher": the only way to send telemetry once local authentication is disabled.
var metricsPublisherRoleId = '3913510d-42f4-4e42-8a64-420c390055eb'

@description('Daily ingestion cap of the workspace, in GB. A runaway log loop cannot turn into a surprise bill.')
param dailyQuotaGb int = 1

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: workspaceName
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: dailyQuotaGb }
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: appInsightsName
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: workspace.id
    IngestionMode: 'LogAnalytics'
    // Telemetry is accepted only with a Microsoft Entra token (Monitoring Metrics Publisher). The connection string
    // that the app receives is therefore not a credential.
    DisableLocalAuth: true
  }
}

// Azure creates this rule on its own for every Application Insights resource, untagged, and wires it to a shared action
// group that it keeps in whichever resource group of the subscription got an Application Insights first (here, another
// project's). Declaring it takes it over: it carries our tags and depends on nothing outside this group. It notifies nobody
// until S11 adds alert routing; findings still show in the portal.
resource failureAnomalies 'Microsoft.AlertsManagement/smartDetectorAlertRules@2021-04-01' = {
  name: 'Failure Anomalies - ${appInsightsName}'
  location: 'global'
  tags: tags
  properties: {
    description: 'Failure Anomalies notifies you of an unusual rise in the rate of failed HTTP requests or dependency calls.'
    state: 'Enabled'
    severity: 'Sev3'
    frequency: 'PT1M'
    detector: { id: 'FailureAnomaliesDetector' }
    scope: [appInsights.id]
    actionGroups: { groupIds: [] }
  }
}

resource appPublishes 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: appInsights
  name: guid(appInsights.id, appIdentityPrincipalId, metricsPublisherRoleId)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', metricsPublisherRoleId)
    principalId: appIdentityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

output workspaceId string = workspace.id
output appInsightsId string = appInsights.id
output appInsightsName string = appInsights.name
output appInsightsConnectionString string = appInsights.properties.ConnectionString
