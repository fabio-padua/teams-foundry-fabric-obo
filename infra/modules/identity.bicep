param location string
param tags object
param identityName string

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-07-31-preview' = {
  name: identityName
  location: location
  tags: tags
}

output identityResourceId string = identity.id
output principalId string = identity.properties.principalId
output clientId string = identity.properties.clientId
