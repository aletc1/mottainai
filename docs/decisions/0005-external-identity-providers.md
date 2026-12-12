# 0005 · Sign-in only through Google and Microsoft (OpenID Connect, BFF)

**Status:** accepted (S4, 2026-12-12). Supersedes the earlier plan of ASP.NET Core Identity with local passkeys.

## Context

A family finance app should not run its own credential store. Passwords and passkeys would make us responsible for enrolment, recovery and
phishing-resistance. The users already have Google and Microsoft accounts with their own recovery and (optional) 2-step verification.

## Decision

**Sign-in is only through Google and Microsoft with OpenID Connect.** There are no local passwords or passkeys: no `SignInManager`, no password
endpoint, and a check constraint keeps `AspNetUsers.password_hash` null. ASP.NET Core Identity is kept only for users and external logins
(`AspNetUsers`, `AspNetUserLogins`).

**Backend-for-frontend.** ASP.NET Core is the confidential OIDC client (authorization code + PKCE S256, `state` and `nonce` validated, client secret
server-side, `SaveTokens = false`, no userinfo call). The browser never receives an access, ID or refresh token: it holds one session cookie.

**Session cookie** `__Host-mottainai`: `Secure`, `HttpOnly`, `Path=/`, no `Domain`, **`SameSite=Lax`**. Strict would drop the cookie on the first
request after any cross-site navigation: the provider's redirect to `/auth/callback/*` (the link flow could not see who is signed in) and every link
opened from WhatsApp or e-mail (the app would look signed out). Lax withholds the cookie from cross-site POST, `fetch` and frames, and every state
change is a POST protected as described below. The OIDC correlation and nonce cookies are Lax too, which works because `response_mode=query`.

**Server-side sessions.** The cookie holds an opaque id; the ticket lives in `auth_sessions` (PostgreSQL, tenant-agnostic, protected with Data
Protection). Deleting rows revokes: logout, "sign out of all devices", and removal of a member (immediate). Lifetimes: **sliding 7 days idle, absolute
30 days** (a phone PWA used a few times a week; re-authentication is one tap while the provider keeps its session; a lost phone is exposed for at most a
month). Data Protection keys are persisted in PostgreSQL and wrapped with a Key Vault key, so cookies survive restarts, revisions and replicas.

**Microsoft: `/common` authority, custom issuer validator.** The multi-tenant metadata has the issuer `https://login.microsoftonline.com/{tenantid}/v2.0`.
`TenantIssuerValidator` replaces `{tenantid}` with the token's `tid` (a GUID) and requires an exact match, so a token is valid only if its issuer is
the one of the tenant it claims; the personal-account tenant is `9188040d-6c67-4c5b-b112-36a304b66dad`. We chose this over Microsoft.Identity.Web
because that library brings its own configuration model, token cache and handler for one provider, and we want the same plain `AddOpenIdConnect`
shape for Google, Microsoft and the mock provider used in tests. Identity key: `tid:oid`. **Google** uses OIDC against its discovery document (not
the plain OAuth2 handler); identity key: `sub`. The Microsoft client credential is a client secret from Key Vault; a managed-identity federated
credential is supported by a setting but not the default, because Microsoft Learn does not document it for personal-account users on `/common`.

**Never by e-mail.** An account is never created, matched or linked by e-mail (the "nOAuth" class: e-mail claims are mutable or unverified). E-mail and
name are stored for display. A unit test proves two identities with the same e-mail stay separate, and an architecture test bans e-mail lookups in
product code. **One deliberate exception**, fenced: the platform-administrator nomination below.

**No public sign-up.** An unknown identity without a valid invitation is rejected with a friendly page and no user row. Members join by invitation:
a random 256-bit token, stored hashed (SHA-256), single use (optimistic concurrency), expiring (72 h), revocable. The link is
`/invite#<token>`: a URL fragment never reaches a server, trace or Referer, and the SPA POSTs it to `/auth/invitation`, which sets an encrypted
short-lived "intent" cookie that the login redirect carries through the provider round trip.

**Platform administrator.** The first administrator is nominated by e-mail in configuration (`Auth:PlatformAdminEmails`, from Key Vault or
user-secrets, never committed). That e-mail only *nominates*: the identity is promoted at its first sign-in only if (1) there is no platform admin yet,
and (2) the provider vouches for the address (Google `email_verified`; Microsoft only for personal accounts, whose e-mail Microsoft owns: an Entra
tenant admin can set any e-mail on a work account). From then on the administrator is the identity key; the e-mail list can never create another one.
The administrator manages families at `/admin` (metadata only: name, member and invitation counts) and has no access to any family's data.

**CSRF and API.** Unsafe requests need (1) `Sec-Fetch-Site: same-origin` and/or an `Origin` equal to the public origin, (2) the custom header
`X-Mottainai-Request`, and (3) the ASP.NET antiforgery token from `GET /auth/csrf` in `X-XSRF-TOKEN`. GET endpoints have no side effects. `/api/*` and
`/auth/*` answer 401/403 `application/problem+json`, never a redirect.

**Rate limiting** is a global limiter partitioned by path, placed before authentication, because the OIDC callbacks are handled inside the
authentication middleware and never reach endpoint-level limiters. The partition key is the client address that Front Door writes (`X-Azure-ClientIP`),
falling back to the socket address; the origin is also reachable directly, which a client could use to vary the header. Accepted for a two-person app;
S11 revisits it together with enforcing the Front Door id.

**MFA.** We cannot enforce multi-factor on consumer Google or Microsoft accounts (no reliable `amr`/`acr`). The Account page recommends enabling
2-step verification or passkeys at the provider. This is the honest limit of delegating authentication.

## Consequences

- Two narrow system-scope uses exist ("before a tenant is known"): the membership lookup at sign-in and the invitation lookup by token hash; plus the
  platform admin's tenant listing. Each runs in its own DbContext and returns plain values ([0002](0002-tenancy-model.md)).
- Removing a member revokes their sessions and logins at once; the membership and user rows are deleted unless something references them (joint-account
  shares, connectors), in which case the API answers 409 until those are reassigned.
- The invitation, callback and e-mail-bearing URLs are kept out of logs: `url.query` is redacted for `/auth/callback/*` and the invitation token
  never leaves the browser except in a POST body.
- If the platform admin loses their provider account, there is no e-mail-based recovery by design: link the second provider beforehand.
