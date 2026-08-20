param location string = 'global'
param tags object
param botName string
param botAppClientId string

@secure()
param botAppClientSecret string

param tenantId string
param messagingEndpoint string

resource bot 'Microsoft.BotService/botServices@2022-09-15' = {
  name: botName
  location: location
  tags: tags
  kind: 'azurebot'
  sku: {
    name: 'F0'
  }
  properties: {
    displayName: 'Teams Foundry Fabric OBO'
    endpoint: messagingEndpoint
    msaAppId: botAppClientId
    msaAppType: 'SingleTenant'
    msaAppTenantId: tenantId
  }
}

resource teamsChannel 'Microsoft.BotService/botServices/channels@2022-09-15' = {
  parent: bot
  name: 'MsTeamsChannel'
  location: location
  properties: {
    channelName: 'MsTeamsChannel'
    properties: {
      isEnabled: true
    }
  }
}

resource oauthConnection 'Microsoft.BotService/botServices/connections@2022-09-15' = {
  parent: bot
  name: 'fabric-obo'
  location: location
  properties: {
    serviceProviderId: '30dd229c-58e3-4a48-bdfd-91ec48eb906c'
    serviceProviderDisplayName: 'Azure Active Directory v2'
    clientId: botAppClientId
    clientSecret: botAppClientSecret
    scopes: 'api://botid-${botAppClientId}/access_as_user'
    parameters: [
      {
        key: 'ClientId'
        value: botAppClientId
      }
      {
        key: 'ClientSecret'
        value: botAppClientSecret
      }
      {
        key: 'TenantId'
        value: tenantId
      }
      {
        key: 'TokenExchangeUrl'
        value: 'api://botid-${botAppClientId}'
      }
    ]
  }
}

output botName string = bot.name
