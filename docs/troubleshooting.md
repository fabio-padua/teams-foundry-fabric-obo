# Troubleshooting

## Teams repeatedly asks for consent

- Confirm the OAuth connection is named exactly `fabric-obo`.
- Confirm its scope is
  `api://botid-<BOT_APP_CLIENT_ID>/access_as_user`.
- Confirm `webApplicationInfo.resource` uses the same URI.
- Confirm both Teams client IDs are pre-authorized.

## OBO exchange fails

- Confirm the bot app has delegated Azure SQL `user_impersonation`.
- Grant admin consent after adding the permission.
- Confirm token A targets the bot API, not Graph or SQL.
- Confirm the app secret in Key Vault matches the OAuth connection secret.
- Confirm the tenant is the Fabric resource tenant.

## Fabric login fails

- Confirm the endpoint ends in `.datawarehouse.fabric.microsoft.com`.
- Set the exact item name as `FabricSql__Database`.
- Grant item Read plus SQL `SELECT` on `[app].[v_SalesOrders]`.
- Check TCP 1433 egress.
- Run `fabric/03-verify-user-context.sql` using the same user.

## User sees another user's rows

Stop the deployment and investigate immediately:

- confirm pooling is still disabled;
- confirm RLS policy is enabled;
- inspect the delegated `USER_NAME()` for both users;
- confirm no managed identity or service principal has Fabric access;
- confirm no Foundry conversation persistence was added.

## Foundry agent isn't found

Run:

```pwsh
$env:FOUNDRY_PROJECT_ENDPOINT = '<project-endpoint>'
$env:FOUNDRY_MODEL_DEPLOYMENT = 'gpt-4.1-mini'
$env:FOUNDRY_AGENT_NAME = 'teams-fabric-sales-agent'
dotnet run --project tools/TeamsFoundryFabricOBO.AgentProvisioner
```

The runtime resolves and caches the latest published version when
`Foundry__AgentVersion` is blank.

## `azd up` fails in post-provision

Foundry role assignments can take several minutes to propagate. Wait, run
`az login` again if necessary, and rerun the provisioner command above.

## App Service can't read the bot secret

- Confirm the web app uses the deployed user-assigned managed identity.
- Confirm it has Key Vault Secrets User on the vault.
- Confirm `keyVaultReferenceIdentity` points to that identity.
- Restart the web app after RBAC propagation.
