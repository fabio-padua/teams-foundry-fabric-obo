param location string
param tags object
param webAppName string
param appServicePlanName string
param keyVaultName string
param appInsightsName string
param identityResourceId string
param identityPrincipalId string
param identityClientId string
param tenantId string
param botAppClientId string

@secure()
param botAppClientSecret string

param projectEndpoint string
param foundryAgentName string
param foundryAgentVersion string
param fabricSqlServer string
param fabricSqlDatabase string

var keyVaultSecretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6'

resource appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: appInsightsName
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  tags: tags
  properties: {
    tenantId: tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
    enablePurgeProtection: true
    publicNetworkAccess: 'Enabled'
  }
}

resource botSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'bot-client-secret'
  properties: {
    value: botAppClientSecret
  }
}

resource keyVaultReader 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, identityPrincipalId, keyVaultSecretsUserRoleId)
  scope: keyVault
  properties: {
    principalId: identityPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId(
      'Microsoft.Authorization/roleDefinitions',
      keyVaultSecretsUserRoleId)
  }
}

resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: appServicePlanName
  location: location
  tags: tags
  kind: 'linux'
  sku: {
    name: 'B1'
    tier: 'Basic'
    capacity: 1
  }
  properties: {
    reserved: true
  }
}

resource app 'Microsoft.Web/sites@2023-12-01' = {
  name: webAppName
  location: location
  tags: union(tags, {
    'azd-service-name': 'agent'
  })
  kind: 'app,linux'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityResourceId}': {}
    }
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    keyVaultReferenceIdentity: identityResourceId
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|9.0'
      alwaysOn: true
      ftpsState: 'Disabled'
      http20Enabled: true
      minTlsVersion: '1.2'
      appSettings: [
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsights.properties.ConnectionString
        }
        {
          name: 'AZURE_CLIENT_ID'
          value: identityClientId
        }
        {
          name: 'ASPNETCORE_ENVIRONMENT'
          value: 'Production'
        }
        {
          name: 'TokenValidation__Audiences__0'
          value: botAppClientId
        }
        {
          name: 'TokenValidation__TenantId'
          value: tenantId
        }
        {
          name: 'Connections__ServiceConnection__Settings__AuthType'
          value: 'ClientSecret'
        }
        {
          name: 'Connections__ServiceConnection__Settings__AuthorityEndpoint'
          value: '${environment().authentication.loginEndpoint}${tenantId}'
        }
        {
          name: 'Connections__ServiceConnection__Settings__ClientId'
          value: botAppClientId
        }
        {
          name: 'Connections__ServiceConnection__Settings__ClientSecret'
          value: '@Microsoft.KeyVault(SecretUri=${botSecret.properties.secretUriWithVersion})'
        }
        {
          name: 'Foundry__ProjectEndpoint'
          value: projectEndpoint
        }
        {
          name: 'Foundry__AgentName'
          value: foundryAgentName
        }
        {
          name: 'Foundry__AgentVersion'
          value: foundryAgentVersion
        }
        {
          name: 'FabricSql__Server'
          value: fabricSqlServer
        }
        {
          name: 'FabricSql__Database'
          value: fabricSqlDatabase
        }
        {
          name: 'WEBSITE_RUN_FROM_PACKAGE'
          value: '1'
        }
      ]
    }
  }
  dependsOn: [
    keyVaultReader
  ]
}

output webAppName string = app.name
output webAppUrl string = 'https://${app.properties.defaultHostName}'
output keyVaultName string = keyVault.name
