# Live validation

Unit tests validate the token boundary, function loop, argument validation, and
SQL parameterization without contacting Azure. Complete identity validation
requires a real tenant.

## Test identities

Create two ordinary users:

- User A owns East rows and replaces `<USER-A-UPN>` in the sample script.
- User B owns West rows and replaces `<USER-B-UPN>` in the sample script.

Grant both item Read and `SELECT` on the approved view. Do not grant workspace
Contributor/Admin or broad ReadData while testing least privilege.

## Required scenarios

1. **User identity**
   - Run `SELECT USER_NAME(), DB_NAME()` with each delegated token.
   - Confirm Fabric reports the expected user and item.
2. **Concurrent isolation**
   - Ask both users questions simultaneously for at least 20 iterations.
   - Confirm no rows or reported identity cross between users.
3. **RLS**
   - Confirm User A and User B receive disjoint datasets.
   - Confirm zero rows aren't presented as proof of authorization.
4. **CLS**
   - Confirm approved view columns succeed.
   - Confirm a restricted-column test query fails.
5. **Revocation**
   - Remove a user's SQL grant and verify the next request fails closed.
6. **Conditional Access**
   - Apply an MFA/sign-in-frequency policy and verify consent/interaction is
     surfaced instead of switching identities.
7. **Shared conversations**
   - Confirm the Teams package can't be installed in group or channel scope.
   - If the bot receives a non-personal activity, confirm it refuses the query.
8. **Negative query tests**
   - Include quotes, SQL comments, and DDL keywords in region input.
   - Confirm they remain parameter values.

Do not print or capture tokens in test output. Use correlation IDs to join
Application Insights and Foundry traces.
