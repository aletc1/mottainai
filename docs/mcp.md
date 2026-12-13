# MCP server for Claude (S9)

Status: implemented and tested locally. It is ✅ only once a person has connected Claude in production and the "Done when" of S9 in [milestone-1-sessions.md](milestone-1-sessions.md) has been run
(the certificates of [infra.md](infra.md) section 13 must exist first).

## Purpose

From Claude (web, desktop, mobile or Claude Code) a person adds a custom connector `https://<domain>/mcp`, signs in with the same Google or Microsoft account they use in the app, consents,
and can then ask Claude to search movements, reclassify them, manage categories, tags and rules, and read totals and evolution. Claude acts **with that person's own access to their family's
data and nothing more**. Every write is a draft that the person reviews first and can undo.

Out of scope on purpose, so a connection cannot reach them: connectors, bank connections, keys, members and invitations, deleting data, "Sync now" and merging categories. The one thing a connection **can** delete is a **dashboard card** (below): it is configuration, a saved way of looking at the data, and no movement is touched.

## How to connect

- **Claude on the web, desktop or mobile**: Settings → Connectors → Add custom connector → URL `https://<domain>/mcp`. Leave the OAuth client fields empty: Claude identifies itself with a
  published metadata document (`https://claude.ai/oauth/mcp-oauth-client-metadata`), which this server fetches and validates. Sign in, read the consent screen, **Allow**.
- **Claude Code**: `claude mcp add --transport http mottainai https://<domain>/mcp`, then `/mcp` inside Claude Code and choose *Authenticate*. It registers itself dynamically and uses a loopback
  redirect (`http://localhost:<port>/callback`, any port).
- **Any other client** (MCP Inspector, ...): the server advertises dynamic client registration (`POST /oauth/register`), so a compliant client needs only the URL.
- **Locally**: `aspire run` serves the API on `https://localhost:7443`; with Vite on `http://localhost:5273` proxying `/mcp`, `/oauth` and `/.well-known`. The mock OIDC provider of the AppHost
  does the sign-in.

The consent screen (`/consent`) says "Unverified application", leads with the host that identifies the client (the host of its metadata document, or the host it asks to be sent back to) and
shows the family. The name a client gives itself is shown but never trusted. The person can untick *Change how it is classified* (`finance.write`): the connection is then read-only.

To disconnect: Account → **Connected apps** → Disconnect. It takes effect on the client's next call.

## Scopes

| Scope | Lets the connection |
|---|---|
| `finance.read` (always granted) | Use the 11 read tools. |
| `finance.write` (optional) | Also use the 10 write tools. |
| `offline_access` | Stay connected: a refresh token (14 days, rotating) instead of signing in again every hour. |

The tool list a connection sees depends on its scopes, and every call is checked again: a tool nobody classified is treated as a write tool (fail closed).

## Tools (25, no meta-tools)

Every tool is a thin adapter over an S8 handler, always with origin `Mcp`. Nodes are named by **path** (`Housekeeping/Taxes`), never by id alone.

**Read** (`finance.read`):

| Tool | What it does |
|---|---|
| `search_transactions` | Filters by text, dates, account, holder, amount, sign, movement type, status, category or tag subtree, "uncategorised"; sorted and paged (≤ 100 per page). |
| `get_transaction` | One movement with who decided its category and tags, the bank's extra fields, and the change sets that touched it. |
| `get_category_tree`, `get_tag_tree` | The trees with paths, ids and counts. |
| `spending_summary` | A node's total, split by its direct children, one line per currency; pending apart. |
| `category_evolution` | Monthly or yearly series for a node, optionally split by children. |
| `list_rules`, `get_rule` | Rules with their actions shown as paths, and a rule's versions. A counterparty IBAN is only ever its masked form. |
| `preview_rule` | A dry run over the whole history: matches, how many a person locked, how many would change, the diff, a sample, or the errors with their location. Writes nothing. |
| `list_accounts` | Accounts with holders, balance and masked IBAN. |
| `list_change_sets` | The history of bulk changes; with an `id`, one set with its items before and after. |
| `list_dashboard_cards` | The family's own home-page cards with what each row adds up to for a period (the current month by default): one total per currency, booked only, and how many movements are counted by more than one row. Titles and labels are family data. |

**Write** (`finance.write`, all annotated as destructive):

| Tool | Behaviour |
|---|---|
| `create_category`, `create_tag` | Create by path, with missing ancestors. Applied at once; an existing node is returned unchanged. |
| `update_category`, `update_tag` | One change per call: rename, move, archive or restore, or style. Applied at once. **No merge**: reclassify the movements, then archive. |
| `propose_reclassification` | Select by ids **or** filters; set a category, a movement type, tags to add or remove, or reset to automatic. Returns a **draft**. Changes nothing. |
| `create_rule`, `update_rule`, `disable_rule` | Save the rule (live for future syncs at once) and return a **draft** that would apply it to, or (when disabling) revert it from, the history. |
| `create_dashboard_card`, `update_dashboard_card`, `delete_dashboard_card` | The family's own cards ([dashboard.md](dashboard.md) section 3b): a title and up to 12 rows, each a label and a `categoryPath` and/or `tagPath` (each with its subtree) and a sign (`net`, `debit` or `credit`). Applied at once, audited with ids and counts (never titles or labels), and they move no movement. `update_dashboard_card` replaces **all** the rows when it is given rows. `delete_dashboard_card` is the only delete a connection has (a named exception in `McpToolCatalogueTests`); a card is a saved view, not data. At most 20 cards per family. |
| `apply_change_set` | Applies a draft, atomically, once the person agreed. |
| `undo_change_set` | Reverts an applied set row by row, unless a row changed since. |

Tree edits apply immediately because they are the person's own structure, are audited and move no movement. Everything that moves movements is **propose → show the diff → apply → undo**
([ADR 0016](decisions/0016-mcp-two-step-writes.md)): a draft expires after 15 minutes, and a connection can neither propose, apply nor undo a set of more than 2,000 movements
(`Classification:MaxItemsMcp`; a larger one made in the app must be handled in the app).

Results are compact and paged. Amounts are signed decimals with **each row's own currency**; the server never adds across currencies. Refusals are `isError: true` results with a message that says
what to do next, never a stack trace, a header or a token.

The server also sends **instructions** (`McpGuidance`): the data model (one category, many tags, subtree totals), how to read amounts, the propose-then-apply discipline, what is out of scope and
the untrusted-text rule. A test pins that they only name tools that exist and stay short.

## Security model

- **Audience isolation** ([ADR 0014](decisions/0014-mcp-audience-isolation.md)). `/mcp` accepts *only* an OpenIddict access token whose audience is `https://<domain>/mcp` (RFC 8707): the
  audience is set in code, never read from the request. `/api` and `/auth` accept *only* the cookie session and answer `401 bearer-not-accepted` to any `Authorization` header. Both directions
  are tested with real tokens.
- **Tenant binding at consent** ([ADR 0015](decisions/0015-mcp-tenant-binding-at-consent.md)). The family is taken from the person's session when they press Allow and is a claim of the token;
  nothing the client sends can change it. It is never derived from an e-mail. Membership is re-proven on every call (`TenantScopeMiddleware`) and on every refresh.
- **Consent** is a single-use ticket (stored hashed, 5 minutes) bound to user, client, redirect URI, PKCE challenge, family and scopes, carried in a `__Host-` cookie; the approve and deny calls pass
  Origin, the custom header and the antiforgery token. The redirect URI must match one the client registered, exactly (a loopback address matches on any port).
- **Clients**: Client ID Metadata Documents only from `Mcp:AllowedMetadataHosts` (default `claude.ai`, `claude.com`), fetched with an SSRF guard (public addresses only, no redirects, 5 s, JSON,
  64 KB, budgets), or dynamic registration (JSON ≤ 16 KB, public clients, 20 per hour per address). Unused dynamic clients are pruned after 30 days.
- **Tokens**: authorisation code + PKCE S256 only, public clients, access token 1 hour, refresh token 14 days and rotating (a replay beyond a 30-second leeway kills the connection); the access
  token is an encrypted JWT, signed and encrypted with certificates from Key Vault. No token ever reaches the SPA: the consent page only learns where to navigate next.
- **Revocation is immediate**: the guard reads the authorisation's status on **every** call (uncached, so it holds across replicas). Ways to end a connection: Account → Connected apps,
  `/oauth/revoke` (revokes the whole authorisation, access token included), removing the member, and `Mcp:Enabled=false` (`/mcp`, registration and the discovery documents answer 404).
- **Limits**: per connection 120 calls/min and 4 concurrent (+4 queued), per person 360 calls/min, all answered `429` with `Retry-After`; writes have a lower quota (30/min per connection, 60/min per
  person) that is refused as a tool error saying how long to wait. Configuration `Mcp:*`.
- **Audit**: one `mcp.tool.called` row per call with origin, client, tool and outcome; **never arguments or results**. The change sets carry origin `Mcp`; consent, denial and revocation are audited.
  Logs and traces hold ids and codes only (a test feeds sentinels through every tool and greps the logs).
- **Prompt injection**. Descriptions, counterparty names and references come from banks and from whoever sends a payment. They are returned **only** inside a `bankText` object marked
  `trust: "untrusted"`, with a one-line reminder in each result and in the server instructions; no application field ever carries them. Writes are drafts: nothing in a movement's text can apply a
  change, and `apply_change_set` is meant to follow the person's agreement, not the model's initiative. The tests use a malicious Bizum concept.

## Endpoints

| Route | Purpose |
|---|---|
| `POST /mcp` | The MCP server (Streamable HTTP, stateless). Bearer only. |
| `GET /.well-known/oauth-protected-resource[/mcp]` | RFC 9728 metadata. |
| `GET /.well-known/oauth-authorization-server`, `/openid-configuration` | Authorisation server metadata, with `registration_endpoint`, `client_id_metadata_document_supported`, `none` as token auth method. |
| `GET /oauth/authorize`, `POST /oauth/token`, `POST /oauth/revoke`, `POST /oauth/register` | The authorisation server. Sign-in is delegated to the S4 login. |
| `GET /api/oauth/consent`, `POST .../approve`, `POST .../deny` | The consent screen's API (cookie session, three CSRF layers). |
| `GET /api/account/connected-apps`, `POST .../{id}/revoke` | Account → Connected apps. |
| SPA `/consent` | The consent screen. |

An unauthenticated call to `/mcp` answers `401` with `WWW-Authenticate: Bearer resource_metadata="..."`: that is what makes Claude start the sign-in.

## Troubleshooting

- *Claude says it cannot connect / loops on sign-in*: the endpoint must answer a real HTTP 401 with the `resource_metadata` pointer. Check the Front Door/WAF does not block `POST /mcp`,
  `/oauth/token` or `/oauth/register`, and that `Auth:PublicOrigin` is the public URL.
- *"Connecting applications is switched off"*: `Mcp:Enabled=false`.
- *A tool is missing*: the connection has only `finance.read`. Disconnect it and connect again leaving *Change how it is classified* ticked.
- *"too large for a connection"*: the change set has more than 2,000 movements. Narrow the filter (date range, account) and do it in steps, or use the app.
- *A draft "expired"*: they last 15 minutes. Ask Claude to propose it again.
- *Connected, then 401 after an hour*: the connection has no `offline_access`, or it was disconnected, or the person left the family.
- *Many 429s*: Claude is calling in parallel; the limits are in `Mcp:*`.

## Testing

- Unit: grant and redirect rules, the CIMD resolver, budgets, request parsing, limits and quota, the tool catalogue (every tool classified, read ⇔ read-only, nothing out of scope, instructions only name real tools).
- Integration (Testcontainers, the real host): audience in both directions, discovery, consent (single use, CSRF, Origin, binding), scopes, DCR/CIMD, exact redirects, revocation, member removal, kill
  switch, limits, every tool with tenant isolation, the two-step change sets (draft changes nothing, apply, undo, expiry, size), prompt-injection fixtures, no tokens or financial data in logs or
  errors, and the whole journey through the **official C# MCP client**.
- Playwright (`e2e/tests/mcp.spec.ts`): dynamic registration, sign-in through the mock provider, the consent screen under the CSP, Allow and Cancel, the token on `/mcp` and not on `/api`, Connected
  apps → Disconnect.
