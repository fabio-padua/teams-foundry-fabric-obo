# Security model

## Trust boundaries

| Boundary | Control |
| --- | --- |
| Azure Bot to backend | Connector JWT validation |
| Teams user to OAuth token | Bot Framework token store and Teams SSO |
| Token A to token B | Entra OBO with fixed SQL scope |
| Foundry to application | Strict function names and JSON schemas |
| Application to Fabric | Fixed parameterized SQL and delegated token |
| Fabric rows/columns | SQL grants, RLS, and CLS |

## Threats and mitigations

### Prompt injection requests arbitrary SQL

The model has no generic SQL function. Function schemas expose only dates,
region, and a bounded limit. SQL identifiers and command text are constants in
the application assembly.

### Token disclosure to the model

`DelegatedUserSqlContext.AccessToken` has `JsonIgnore`; `ToString()` redacts it.
Foundry adapters receive only the prompt and sanitized function outputs.
Telemetry logs correlation ID, function name, and call ID, never arguments,
tokens, authorization headers, result rows, or user claims.

### Cross-user data leakage

- Each Teams turn uses its own delegated SQL token.
- The Teams package permits personal chat only.
- Foundry conversations aren't shared or persisted.
- SQL connection pooling is disabled.
- The function dispatcher requires the per-turn delegated context.
- Live validation includes concurrent two-user RLS tests.

### Expired or revoked tokens

The Agents SDK obtains the OBO token immediately before the agent run. A failed
Fabric login fails closed; the code doesn't retry permission/login errors and
never falls back to managed identity.

### SQL injection

All values use typed `SqlParameter` instances. Tests prove an injection payload
remains a parameter value and never appears in command text.

### Excessive data return

- maximum date range: 366 days
- maximum top-product count: 20
- fixed summary cap: 100 regions
- SQL timeout: 15 seconds
- Foundry timeout: 90 seconds
- maximum function rounds: 6
- Teams output budget: 20,000 characters

### Secret exposure

The deployment accepts the client secret as a secure parameter and stores it in
Key Vault. App Service uses a Key Vault reference. Secrets and local settings
are excluded by `.gitignore`.

## Production hardening

Before production:

1. Replace the client secret with certificate or federated credentials where
   supported by the complete Bot/OAuth topology.
2. Use private networking for Foundry, Key Vault, and application ingress where
   organizational requirements demand it.
3. Put WAF/API Management in front of custom public endpoints if added.
4. Add distributed state before scaling the bot beyond one instance.
5. Configure Conditional Access and test claims challenges end to end.
6. Add Defender for Cloud, secret rotation, diagnostic settings, and alerting.
7. Review whether function output may contain regulated data before enabling
   detailed Foundry tracing.
8. Keep Fabric views and grants in a reviewed database deployment pipeline.

## Explicit non-goals

- Arbitrary natural-language-to-SQL
- unattended/background access as a user
- channel-scope silent SSO
- cross-tenant access without an explicit tenant allowlist
- persistence of user access or refresh tokens
