# Setup and deployment

## 1. Create the Entra app registration

Create a single-tenant app registration in the same tenant as Fabric.

1. Record its application/client ID and tenant ID.
2. Set the requested access-token version to `2`.
3. Set the Application ID URI to:

   ```text
   api://botid-<BOT_APP_CLIENT_ID>
   ```

4. Expose delegated scope `access_as_user`.
5. Pre-authorize the Teams clients:

   | Client | Application ID |
   | --- | --- |
   | Teams desktop/mobile | `1fec8e78-bce4-4aaf-ab1b-5451cc387264` |
   | Teams web | `5e3ce6c0-2b1f-4285-8d4b-75ee78787346` |

6. Add web redirect URI:

   ```text
   https://token.botframework.com/.auth/web/redirect
   ```

7. Add delegated API permission **Azure SQL Database / user_impersonation**.
8. Grant tenant-wide admin consent.
9. Create a client secret for deployment. Production deployments should rotate
   it regularly; `azd` stores the supplied value in Key Vault.

`entra/app-registration.manifest.template.json` shows the relevant manifest
shape. Replace every placeholder and use newly generated GUIDs.

## 2. Prepare Fabric

1. Create or select a Fabric Warehouse. The included DDL/DML scripts don't run
   against a read-only Lakehouse SQL analytics endpoint.
2. Copy its SQL endpoint:

   ```text
   <guid>.datawarehouse.fabric.microsoft.com
   ```

3. Record the exact item/database name.
4. Replace `<USER-A-UPN>` and `<USER-B-UPN>` in
   `fabric/01-schema-and-sample-data.sql`, then run it.
5. Edit the security group placeholder in
   `fabric/02-rls-and-grants.template.sql`, then run it.
6. Grant each test user or group Fabric item **Read** access.
7. Avoid `ReadData` and `ReadAll` unless that broader access is intentional.
8. Run `fabric/03-verify-user-context.sql` as each test user.

The runtime managed identity should not receive Fabric access.

## 3. Provision Azure resources

Use Azure Developer CLI 1.31 or later:

```pwsh
az login --tenant <fabric-tenant-id>
azd auth login
azd env new dev
azd env set AZURE_LOCATION northcentralus
azd env set BOT_APP_CLIENT_ID <client-id>
azd env set BOT_APP_CLIENT_SECRET <secret-value>
azd env set FABRIC_SQL_SERVER <guid>.datawarehouse.fabric.microsoft.com
azd env set FABRIC_SQL_DATABASE <exact-item-name>
azd up
```

The deployment creates:

- App Service and Basic Linux plan
- Azure Bot with Teams channel
- Key Vault containing the bot secret
- user-assigned managed identity
- Foundry account, project, and model deployment
- versioned Foundry Prompt Agent
- Application Insights and Log Analytics

The signed-in operator receives Foundry contributor access. The runtime managed
identity receives Foundry inference/project access only.

If RBAC propagation delays the post-provision agent publisher, rerun:

```pwsh
$env:FOUNDRY_PROJECT_ENDPOINT = $env:AZURE_AI_PROJECT_ENDPOINT
$env:FOUNDRY_MODEL_DEPLOYMENT = $env:AZURE_AI_MODEL_DEPLOYMENT_NAME
$env:FOUNDRY_AGENT_NAME = 'teams-fabric-sales-agent'
$output = dotnet run --project tools/TeamsFoundryFabricOBO.AgentProvisioner
$output | Write-Host
$versionLine = $output | Where-Object { $_ -like 'FOUNDRY_AGENT_VERSION=*' } | Select-Object -Last 1
$version = $versionLine.Substring('FOUNDRY_AGENT_VERSION='.Length)
azd env set FOUNDRY_AGENT_VERSION $version
az webapp config appsettings set `
  --resource-group $env:AZURE_RESOURCE_GROUP `
  --name $env:SERVICE_AGENT_NAME `
  --settings "Foundry__AgentVersion=$version"
```

## 4. Verify the Azure Bot OAuth connection

The Bicep deployment creates an OAuth connection with these settings. Verify it
in the deployed Azure Bot resource:

| Setting | Value |
| --- | --- |
| Name | `fabric-obo` |
| Service provider | Azure Active Directory v2 |
| Client ID | Bot app registration client ID |
| Client secret | Current bot app secret |
| Tenant ID | Fabric resource tenant ID |
| Token Exchange URL | `api://botid-<BOT_APP_CLIENT_ID>` |
| Scopes | `api://botid-<BOT_APP_CLIENT_ID>/access_as_user` |

Test the connection in Azure Portal. The initial token must target the bot API;
requesting a Graph or SQL token directly prevents the middle-tier OBO exchange.

## 5. Create the Teams package

Replace these placeholders in `appPackage/manifest.json`:

- `${{TEAMS_APP_ID}}`: a new Teams app GUID
- `${{BOT_APP_CLIENT_ID}}`: Entra app client ID
- `${{BOT_DOMAIN}}`: deployed App Service hostname without `https://`
- `${{DEVELOPER_WEBSITE_URL}}`: approved HTTPS organization/product page
- `${{PRIVACY_URL}}`: approved HTTPS privacy policy
- `${{TERMS_URL}}`: approved HTTPS terms of use

Zip these files at the archive root:

```text
manifest.json
color.png
outline.png
```

Upload the package to Teams and start in a personal chat. Group and channel
scopes are intentionally absent because a shared reply could disclose results
authorized for only the sender.

## 6. Local development

Use a secure public dev tunnel and configure the Azure Bot messaging endpoint to
`https://<tunnel>/api/messages`. Put local values in environment variables or
an ignored `appsettings.Development.json`.

Required .NET configuration keys:

```text
TokenValidation__Audiences__0
TokenValidation__TenantId
Connections__ServiceConnection__Settings__AuthType=ClientSecret
Connections__ServiceConnection__Settings__AuthorityEndpoint
Connections__ServiceConnection__Settings__ClientId
Connections__ServiceConnection__Settings__ClientSecret
Foundry__ProjectEndpoint
Foundry__AgentName
FabricSql__Server
FabricSql__Database
```

Local Foundry authentication uses `DefaultAzureCredential`; sign in with
`az login`. There is no mock authentication mode.
