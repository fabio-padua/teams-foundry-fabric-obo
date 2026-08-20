targetScope = 'resourceGroup'

param location string
param suffix string
param tenantId string
param tags object
param botAppClientId string

@secure()
param botAppClientSecret string

param fabricSqlServer string
param fabricSqlDatabase string
param operatorPrincipalId string
param modelName string
param modelVersion string
param modelDeploymentName string
param foundryAgentVersion string

var baseName = 'tffo-${suffix}'

module observability 'modules/observability.bicep' = {
  name: 'observability'
  params: {
    location: location
    tags: tags
    logAnalyticsName: 'log-${baseName}'
    appInsightsName: 'appi-${baseName}'
  }
}

module identity 'modules/identity.bicep' = {
  name: 'identity'
  params: {
    location: location
    tags: tags
    identityName: 'id-${baseName}'
  }
}

module foundry 'modules/foundry.bicep' = {
  name: 'foundry'
  params: {
    location: location
    tags: tags
    foundryAccountName: 'aif-${baseName}'
    foundryProjectName: 'teams-fabric-obo'
    modelDeploymentName: modelDeploymentName
    modelName: modelName
    modelVersion: modelVersion
    modelCapacity: 20
    identityPrincipalId: identity.outputs.principalId
    operatorPrincipalId: operatorPrincipalId
  }
}

module webApp 'modules/webapp.bicep' = {
  name: 'webapp'
  params: {
    location: location
    tags: tags
    webAppName: 'app-${baseName}'
    appServicePlanName: 'plan-${baseName}'
    keyVaultName: 'kv-${baseName}'
    appInsightsName: observability.outputs.appInsightsName
    identityResourceId: identity.outputs.identityResourceId
    identityPrincipalId: identity.outputs.principalId
    identityClientId: identity.outputs.clientId
    tenantId: tenantId
    botAppClientId: botAppClientId
    botAppClientSecret: botAppClientSecret
    projectEndpoint: foundry.outputs.projectEndpoint
    foundryAgentName: 'teams-fabric-sales-agent'
    foundryAgentVersion: foundryAgentVersion
    fabricSqlServer: fabricSqlServer
    fabricSqlDatabase: fabricSqlDatabase
  }
}

module bot 'modules/bot.bicep' = {
  name: 'bot'
  params: {
    location: 'global'
    tags: tags
    botName: 'bot-${baseName}'
    botAppClientId: botAppClientId
    botAppClientSecret: botAppClientSecret
    tenantId: tenantId
    messagingEndpoint: '${webApp.outputs.webAppUrl}/api/messages'
  }
}

output webAppName string = webApp.outputs.webAppName
output webAppUrl string = webApp.outputs.webAppUrl
output projectEndpoint string = foundry.outputs.projectEndpoint
output botName string = bot.outputs.botName
output keyVaultName string = webApp.outputs.keyVaultName
output identityClientId string = identity.outputs.clientId
