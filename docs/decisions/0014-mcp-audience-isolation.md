# 0014 · MCP: audience isolation between the browser and Claude

**Status:** accepted (S9).

## Context

Mottainai has two kinds of caller. A person in a browser, authenticated by the BFF cookie session of [0005](0005-external-identity-providers.md), uses `/api` and `/auth`. Claude, acting for a
person, uses `/mcp` with an OAuth access token. The two must never be interchangeable: a token that was meant for Claude must not open the REST API (which has no MCP audit, limits or scopes), and the
session cookie must not be an MCP credential. A token handed to a client is also the one thing that, if it leaks, is outside the browser's protections.

## Decision

- **Two credentials, two audiences, one direction each.** `/mcp` accepts only a bearer token issued by our own OpenIddict server with audience `https://<Auth:PublicOrigin>/mcp` (RFC 8707; a trailing
  slash is tolerated). The audience is set **in code** when the token is issued and compared against `McpUrls`, which is built from `Auth:PublicOrigin`, never from the request host or the client's
  `resource` parameter (a different one is `invalid_target`). `/api` and `/auth` accept only the cookie: a request with an `Authorization` header there is refused `401 bearer-not-accepted`
  before authentication runs.
- **`McpRequestGuardMiddleware`** is the only path into `/mcp`: kill switch (404, no challenge) → validate the token (OpenIddict validation only; the cookie is ignored) → audience → a `finance.*`
  scope → the tenant claim → limits → the authorisation's status, read uncached → build the MCP principal. Failures are a real HTTP 401 with `WWW-Authenticate: Bearer resource_metadata=...`, which is what
  makes Claude start the sign-in; an insufficient scope is 403.
- **Revocation is uncached.** One indexed read of the authorisation per call. A cache would make "disconnect" take up to its TTL on the other replica; the extra query is negligible at family scale.
  OpenIddict's own entity cache is disabled for the same reason.
- **Tokens are encrypted JWTs** (opaque to the client; the tenant id is not readable). Access 1 hour, refresh 14 days rotating, reuse detection with a configurable leeway for a retried refresh.
- **Signing and encryption certificates live in Key Vault** (`oauth-signing`, `oauth-encryption`) and are loaded at start-up, newest version signing and every enabled unexpired version validating.
  Production starts only with them (the OpenIddict server runs on every request, so a lazy failure would also break sign-in); Development and the local insecure mode use ephemeral keys, and the test
  factory does too.
- **The deliberate exception to "keys never leave Key Vault"** ([0006](0006-jwt-signing-in-key-vault.md) keeps the connector keys non-exportable): OpenIddict signs and decrypts in process, so these two
  keys are exportable. They protect tokens that live at most 14 days and are bound to one audience, they are read with roles the app already has (`Secrets User`, `Certificates Officer`), and
  rotating them is routine (docs/infra.md section 13).

## Consequences

- A leaked MCP token opens only `/mcp`, only for its family, only with its scopes, for at most an hour, and stops working the moment the person disconnects it.
- A leaked session cookie opens nothing under `/mcp`.
- New routes under `/mcp` are protected by default; a route outside `/mcp`, `/oauth` and `/.well-known` can never be reached by a bearer token.
- Cost: one authorisation read per call, and a certificate step before the first deployment of S9.
