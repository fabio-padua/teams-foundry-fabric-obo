# Teams Foundry Fabric OBO

[![Build](https://github.com/fabio-padua/teams-foundry-fabric-obo/actions/workflows/build.yml/badge.svg)](https://github.com/fabio-padua/teams-foundry-fabric-obo/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

Reference implementation for a Microsoft Teams bot that calls a conventional
Microsoft Foundry prompt agent, executes application-owned functions, and
queries Microsoft Fabric SQL with the signed-in user's delegated identity.

```text
Teams SSO -> M365 Agents SDK -> Foundry Prompt Agent
          -> function_call -> application dispatcher
          -> Entra OBO -> Fabric SQL (user identity, RLS, CLS)
```

This sample deliberately does **not** use the Fabric Data Agent tool. It fills
the public sample gap for direct Fabric Warehouse/Lakehouse SQL access from a
custom Foundry function while preserving the Teams user's authorization.

## What this proves

- Teams obtains an exchangeable Entra token through Azure Bot OAuth.
- The M365 Agents SDK exchanges that token On-Behalf-Of for
  `https://database.windows.net/.default`.
- Foundry sees the user's question and approved function schemas, but never the
  access token.
- The application, not the model, executes two fixed parameterized SQL queries.
- `SqlConnection.AccessToken` opens Fabric as the actual user, so Fabric item
  permissions, SQL grants, row-level security, and column-level security apply.
- SQL connection pooling is disabled by default to prevent cross-user pool
  confusion and stale-token pools.

## Architecture

```mermaid
sequenceDiagram
    actor User
    participant Teams
    participant Bot as Teams bot/backend
    participant Entra
    participant Foundry as Foundry Prompt Agent
    participant Fabric as Fabric SQL endpoint

    User->>Teams: Ask a sales question
    Teams->>Bot: Authenticated Bot activity
    Bot->>Teams: SSO/token exchange when required
    Teams-->>Bot: Token A (aud = bot API)
    Bot->>Entra: OBO for database.windows.net
    Entra-->>Bot: Token B (delegated SQL token)
    Bot->>Foundry: Question only
    Foundry-->>Bot: function_call + business arguments
    Note over Bot: Token B remains in trusted memory
    Bot->>Fabric: Fixed parameterized SQL + Token B
    Fabric-->>Bot: User-authorized rows
    Bot->>Foundry: Sanitized function output
    Foundry-->>Bot: Final answer
    Bot-->>Teams: Answer
```

See [architecture and trust boundaries](docs/architecture.md).

## Function surface

| Function | SQL behavior |
| --- | --- |
| `get_sales_summary` | Aggregates order count and revenue by region |
| `get_top_products` | Returns up to 20 products ordered by revenue |

The model can't provide SQL, schema names, table names, columns, or sort
expressions. Adding a new capability requires a new typed function and a fixed
query in source control.

## Repository layout

```text
src/
  TeamsFoundryFabricOBO.Agent/          Teams bot, SSO, OBO turn handling
  TeamsFoundryFabricOBO.Application/    Function contracts and validation
  TeamsFoundryFabricOBO.Infrastructure/ Foundry Responses and Fabric SQL
tools/
  TeamsFoundryFabricOBO.AgentProvisioner/
infra/                                  azd + Bicep deployment
appPackage/                             Teams app package template
entra/                                  Entra app-registration template
fabric/                                 Sample schema, RLS, and grants
tests/                                  Token-boundary and query-safety tests
```

## Prerequisites

- .NET 9 SDK
- Azure CLI
- Azure Developer CLI 1.31 or later
- A Microsoft 365 tenant where Teams custom app upload is permitted
- Permission to create an Entra app registration and Azure Bot resource
- A Fabric F2/P1 or higher capacity with a Warehouse
- Azure subscription access for Foundry, App Service, Bot Service, and Key Vault

## Build locally

```pwsh
dotnet restore TeamsFoundryFabricOBO.sln
dotnet build TeamsFoundryFabricOBO.sln
dotnet test TeamsFoundryFabricOBO.sln
az bicep build --file infra/main.bicep
```

Running the bot requires real Bot Framework, Entra, Foundry, and Fabric
configuration. There is intentionally no local identity bypass.

## Deploy

1. Complete the [Entra, Teams, and Fabric setup](docs/setup.md).
2. Set the required `azd` environment values:

   ```pwsh
   az login --tenant <fabric-tenant-id>
   azd auth login
   azd env new dev
   azd env set AZURE_LOCATION northcentralus
   azd env set BOT_APP_CLIENT_ID <app-client-id>
   azd env set BOT_APP_CLIENT_SECRET <secret-value>
   azd env set FABRIC_SQL_SERVER <guid>.datawarehouse.fabric.microsoft.com
   azd env set FABRIC_SQL_DATABASE <warehouse-or-sql-endpoint-name>
   azd up
   ```

3. Verify the provisioned Azure Bot OAuth connection named `fabric-obo`.
4. Replace the Teams manifest placeholders, package `appPackage/`, and upload it.
5. Grant test users Fabric item access and SQL `SELECT` on the approved view.

The deployment stores the bot secret in Key Vault, creates the OAuth connection,
gives the web app managed identity Foundry access, publishes and pins the prompt
agent version, and deploys the bot.

## Security defaults

- Single tenant.
- Connector JWT validation is mandatory.
- Access tokens are never serialized, logged, persisted, or sent to Foundry.
- Personal-chat-only scope prevents delegated Fabric results from being posted
  to users who don't share the sender's data permissions.
- Fixed SQL and typed parameters only.
- Bounded date ranges, row counts, timeouts, function rounds, and Teams output.
- Fabric connection pooling disabled.
- No fallback from delegated identity to managed identity or service principal.

Read the [security model and threat analysis](docs/security.md) before adapting
the sample.

## Important limitations

- The sample supports personal chat only. Although Teams bot SSO can operate in
  group chat, posting user-authorized data to a shared conversation would bypass
  the other members' Fabric authorization.
- Fabric and the app registration must be in the intended resource tenant;
  B2B requires additional tenant and workspace configuration.
- The included table/data scripts require a Fabric Warehouse. The application
  can query an existing Lakehouse SQL analytics endpoint, but provisioning its
  Delta tables is outside this self-contained sample.
- The stable Azure SDK package exposes the current Responses types with an
  `OPENAI001` evaluation annotation. Suppression is limited to the two projects
  that use that API, and package versions are pinned.
- This repository can validate code and infrastructure without a tenant, but
  delegated identity, RLS, CLS, Conditional Access, and guest scenarios require
  opt-in live tests with real users.

## Documentation

- [Setup and deployment](docs/setup.md)
- [Architecture](docs/architecture.md)
- [Security model](docs/security.md)
- [Live validation](docs/live-validation.md)
- [Troubleshooting](docs/troubleshooting.md)

## License

[MIT](LICENSE)
