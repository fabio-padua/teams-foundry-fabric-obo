# Architecture

## Identity separation

The application uses two distinct identities:

| Operation | Identity |
| --- | --- |
| Receive Teams activities | Azure Bot application |
| Invoke Foundry | App Service user-assigned managed identity |
| Query Fabric SQL | Signed-in Teams user through OBO |

The managed identity is never granted access to the Fabric Warehouse. This
prevents accidental fallback to an application-wide data identity.

## Token flow

1. Teams calls the bot through Azure Bot Service. The backend validates the
   connector JWT issuer, signature, audience, and lifetime.
2. The `fabric` authorization handler uses the Azure Bot OAuth connection named
   `fabric-obo`.
3. The OAuth connection obtains token A for
   `api://botid-<client-id>/access_as_user`.
4. The Agents SDK uses the confidential bot app registration to exchange token
   A for token B with scope `https://database.windows.net/.default`.
5. `GetTurnTokenAsync` returns token B immediately before the agent run.
6. The token is held in `DelegatedUserSqlContext`, whose token property is
   excluded from JSON serialization and whose string representation is redacted.
7. Only the user's question is sent to Foundry.
8. When Foundry requests a function, the application dispatcher attaches the
   in-memory delegated context and executes the approved Fabric query.
9. The sanitized rows are returned as `function_call_output`.

## Why the token is acquired before Foundry

The M365 Agents SDK owns the Teams OAuth state and can refresh/exchange the token
only in the authenticated turn. Acquiring token B at the turn boundary keeps the
function contract free of identity fields and avoids persisting token A while
Foundry decides whether a tool is required.

## Foundry execution

The backend uses a versioned Foundry Prompt Agent through the Responses API:

1. Submit the user message.
2. Inspect `FunctionCallResponseItem` output.
3. Validate and dispatch every function call.
4. Submit `function_call_output` using the exact call ID.
5. Repeat for at most six rounds.
6. Return final assistant text.

Each Teams turn is stateless in Foundry, and the Teams package allows only
personal chat. A shared conversation could expose one user's delegated results
to members with different Fabric permissions.

## SQL execution

`FabricQueryService` contains fixed queries over `[app].[v_SalesOrders]`.
Model-generated arguments can only become typed parameter values.

`FabricSqlConnectionFactory` sets:

- `Encrypt=Mandatory`
- `TrustServerCertificate=False`
- `MultipleActiveResultSets=False`
- exact `Initial Catalog`
- `Pooling=False`
- the delegated token through `SqlConnection.AccessToken`

Fabric authenticates token B as the user and applies SQL grants, RLS, and CLS.

## Extending the sample

For every new data capability:

1. Define a narrow function schema with `additionalProperties: false`.
2. Add typed input validation in `AgentFunctionDispatcher`.
3. Add a fixed query with explicit columns and parameters.
4. Grant the application user group only the required view/procedure permission.
5. Add unit tests proving untrusted values don't alter command text.
6. Add two-user live tests proving RLS isolation.

Never add a generic `execute_sql` tool.
