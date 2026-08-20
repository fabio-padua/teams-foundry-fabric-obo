targetScope = 'subscription'

@minLength(1)
@maxLength(32)
param environmentName string

param location string = 'northcentralus'

@description('Single-tenant Entra application client ID used by Azure Bot, Teams SSO, and OBO.')
param botAppClientId string

@secure()
@description('Client secret for the bot app registration. Stored in Key Vault by this deployment.')
param botAppClientSecret string

@description('Fabric Warehouse SQL endpoint host used by the self-contained sample.')
param fabricSqlServer string

@description('Exact Fabric Warehouse item name.')
param fabricSqlDatabase string

@description('Signed-in operator principal granted Foundry administration access.')
param operatorPrincipalId string = ''

param modelName string = 'gpt-4.1-mini'
param modelVersion string = '2025-04-14'
param modelDeploymentName string = 'gpt-4.1-mini'
param foundryAgentVersion string = ''

var suffix = toLower(substring(uniqueString(subscription().id, environmentName), 0, 6))
var resourceGroupName = 'rg-tffo-${environmentName}'

resource resourceGroup 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: resourceGroupName
  location: location
  tags: {
    workload: 'teams-foundry-fabric-obo'
    environment: environmentName
    managedBy: 'azd'
  }
}

module platform 'resources.bicep' = {
  name: 'teams-foundry-fabric-obo-platform'
  scope: resourceGroup
  params: {
    location: location
    suffix: suffix
    tenantId: subscription().tenantId
    botAppClientId: botAppClientId
    botAppClientSecret: botAppClientSecret
    fabricSqlServer: fabricSqlServer
    fabricSqlDatabase: fabricSqlDatabase
    operatorPrincipalId: operatorPrincipalId
    modelName: modelName
    modelVersion: modelVersion
    modelDeploymentName: modelDeploymentName
    foundryAgentVersion: foundryAgentVersion
    tags: {
      workload: 'teams-foundry-fabric-obo'
      environment: environmentName
      managedBy: 'azd'
    }
  }
}

output AZURE_LOCATION string = location
output AZURE_RESOURCE_GROUP string = resourceGroup.name
output AZURE_SUBSCRIPTION_ID string = subscription().subscriptionId
output SERVICE_AGENT_NAME string = platform.outputs.webAppName
output SERVICE_AGENT_URI string = platform.outputs.webAppUrl
output AZURE_AI_PROJECT_ENDPOINT string = platform.outputs.projectEndpoint
output AZURE_AI_MODEL_DEPLOYMENT_NAME string = modelDeploymentName
output FOUNDRY_AGENT_NAME string = 'teams-fabric-sales-agent'
output FOUNDRY_AGENT_VERSION string = foundryAgentVersion
output AZURE_BOT_NAME string = platform.outputs.botName
output AZURE_KEY_VAULT_NAME string = platform.outputs.keyVaultName
output AZURE_USER_ASSIGNED_IDENTITY_CLIENT_ID string = platform.outputs.identityClientId
