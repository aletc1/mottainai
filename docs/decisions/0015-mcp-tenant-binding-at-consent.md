# 0015 · MCP: the family is bound once, at consent

**Status:** accepted (S9).

## Context

A person belongs to one family, but the platform administrator, or a future multi-family user, could belong to several. A token must name exactly one family, and no input that Claude (or anything
Claude read) controls may change which one.

## Decision

- **Consent binds the tenant.** When the signed-in person presses Allow, the server reads the tenant from **their cookie session** (never from the request body, the `state` or any client
  parameter) and stores it in a single-use **consent ticket** together with user, client, redirect URI, PKCE challenge and the scopes ticked. The ticket id is stored hashed, expires in 5 minutes, and
  travels to the authorisation endpoint in a `__Host-` `HttpOnly` `SameSite=Lax` cookie. It is consumed by deleting the row (a concurrent second use fails): replaying it, or using it for another
  client, redirect, challenge or user, shows the consent screen again.
- **The token carries it** as the same claim the session already uses (`mottainai:tenant`), plus `sub`, the connection (authorisation) id and the scopes; only the access token carries the subject and tenant,
  the refresh token keeps the whole principal.
- **It is never derived again.** `TenantScopeMiddleware` does not fall back to looking a membership up for an MCP principal: a token without the claim is `401`. The tenant is never inferred from an
  e-mail ([0005](0005-external-identity-providers.md)).
- **Membership is re-proven**, uncached, inside a tenant scope of the *bound* family: on every `/mcp` call and on every refresh (`invalid_grant` if the person is no longer a member). Removing a member
  also revokes their MCP connections.
- **Scopes are narrowed**, never widened: granted = ticket ∩ what the client registered ∩ what the request asked for; `finance.read` is mandatory.
- **One authorisation per consent**, so each connection can be revoked on its own (Account → Connected apps).

## Consequences

- A client cannot switch families or add scopes by editing the authorize request after consent.
- A person who leaves the family loses Claude's access at once, without waiting for the token to expire.
- A person in two families would connect once per family (two consents), by design.
