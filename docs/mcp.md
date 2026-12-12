# MCP server (planned, S9)

> **Status: planned.** Nothing here exists yet. It is the design for S9, condensed and translated from the Ideation document `11-mcp.md` (2026-12-12), with the conflicts found when it was
> compared with this repository resolved or listed as open. It builds on S8 (hierarchical categories and tags, the rules engine, undoable change sets). Reference implementation: the
> sibling Trustalia codebase (`~/Projects/Trustalia`, `Mcp/*`, `OAuth*Controller`, `docs/learnings/mcp-server.md`).

## Purpose

Claude (web, desktop, mobile or Claude Code) as a conversational interface over the family's data: find transactions, create categories, tags and rules, reclassify with a preview, and
answer questions such as "what has Housekeeping cost per year since 2022, split into salary and contributions?". Claude supplies the intelligence; the application supplies exact
numbers and safe operations.

## Principles

1. **No business logic in the MCP.** It is a third entry point (next to the SPA's REST API and the background services) to the same application handlers of S8, with the same tenant
   authorisation and audit.
2. **The application computes the numbers**, never the model: summaries and series come from SQL.
3. **Fail closed**: a tool is read-only only when marked so; everything else needs `finance.write`.
4. **Every write is previewable, audited and reversible** (change sets).
5. **Bank text is untrusted data.** Descriptions of Bizum payments and transfer references are written by third parties: prompt-injection defence.

## Authentication and authorisation

| Aspect | Design |
|---|---|
| Transport | Streamable HTTP, stateless, at `https://<domain>/mcp`; the official `ModelContextProtocol.AspNetCore` SDK |
| Authorisation server | OpenIddict inside the app. The user signs in with Google or Microsoft (S4's flow); no password, no new identity store |
| Discovery | Protected Resource Metadata (RFC 9728) plus the authorisation server's metadata |
| Flow | Authorization code + PKCE (S256), public client, refresh tokens with rotation |
| Consent | An explicit screen; a single-use ticket bound to user, client, redirect URI, PKCE challenge, tenant and scopes; CSRF and `Origin` checks |
| Tenant | Fixed **once, at consent**, in a claim that is **not** called `tid` (Microsoft's `tid` is part of our `tid:oid` identity key); re-checked on every refresh; never taken from headers or `state` |
| Audience | Tokens carry `aud = https://<domain>/mcp` (RFC 8707). `/mcp` accepts only that audience and **`/api` and `/auth` refuse bearer tokens**: the SPA keeps the BFF cookie, so an MCP token never works against the REST API |
| Scopes | `finance.read`, `finance.write`, `offline_access` |
| Lifetime | Access token 1 h, refresh token 14 days with rotation |
| Revocation | Immediate, from the account page, checked on every `/mcp` call (short cache) |
| Limits | Per connection and per user (calls/minute, concurrency) and a lower quota for writes |
| Errors | Never headers or stack traces; a tool refusal returns `isError: true` |
| Switch | `Mcp:Enabled`; off means `/mcp` is a 404 and refresh stops working |

Invariant 10 (no token reaches the browser) holds: MCP tokens are received by Claude's backend, not by the SPA. An architecture test that bans `SignInManager`/`UserManager` must keep
passing, so the consent page reads the existing cookie session rather than adding another sign-in path.

## Tool catalogue (about 20, no meta-tools)

**Read (`finance.read`):** `search_transactions` (text and filters, including a category node with its descendants, tag, amount, sign, uncategorised; paged and compact),
`get_transaction` (with the provenance of its category and tags and the change sets that touched it), `get_category_tree` / `get_tag_tree`, `spending_summary` (rollup of a subtree, by
tag, account, holder or month), `category_evolution` (monthly or yearly series of a node with the breakdown by children), `list_rules` / `get_rule`, `preview_rule` (how many and which
transactions would match, without saving), `list_accounts`, `list_change_sets`.

**Write (`finance.write`, annotated destructive):** `create_category` / `update_category` (by path such as `Housekeeping/Taxes`; rename, move, merge, archive), `create_tag` /
`update_tag`, `propose_reclassification` (returns a **draft change set** with the diff), `create_rule` / `update_rule` (a draft change set showing what it would change over the
history), `apply_change_set` (a draft expires after 15 minutes and is capped at about 2,000 rows), `undo_change_set`, `disable_rule`.

**Not in the MCP, by design:** connectors, bank connections, keys, members and invitations, deleting data, and "Sync now" (it spends the bank's daily allowance).

The server sends short instructions on connecting: category (one) versus tags (many), the tree and rollups, the propose, apply, undo flow, each row's own currency and sign, and that bank
text is third-party data.

## Mapping to the S8 handlers

Every tool is a thin adapter over a request that already exists, with the origin set to `Mcp` ([classification.md](classification.md)). No new logic belongs in the MCP.

| Tool | S8 request (`Application/Commands`) |
|---|---|
| `search_transactions`, `get_transaction` | `Transactions/ListTransactions`, `Transactions/GetTransaction` |
| `get_category_tree`, `get_tag_tree` | `Trees/GetTree` |
| `spending_summary` | `Classification/GetNodeSummary` |
| `category_evolution` | `Classification/GetNodeEvolution` |
| `list_rules`, `get_rule`, `preview_rule` | `Rules/ListRules`, `Rules/GetRule`, `Rules/PreviewRule` |
| `list_change_sets` | `ChangeSets/ListChangeSets`, `ChangeSets/GetChangeSet`, `ChangeSets/GetChangeSetItems` |
| `create_category`, `create_tag` | `Trees/CreateNode` (by `path`, idempotent) |
| `update_category`, `update_tag` | `Trees/RenameNode`, `MoveNode`, `MergeNodes`, `ArchiveNode`, `SetNodeStyle` |
| `propose_reclassification` | `ChangeSets/ProposeReclassification` (ids or a `TransactionFilter`) |
| `create_rule`, `update_rule` | `Rules/SaveRule`, then `Rules/ProposeRuleApply` for the draft over the history |
| `disable_rule` | `Rules/SetRuleEnabled` |
| `apply_change_set`, `undo_change_set` | `ChangeSets/ApplyChangeSet`, `ChangeSets/UndoChangeSet` |

Facts the S8 contract already gives the MCP: the 2,000-row limit for origin `Mcp` is enforced in the service (`change-set-too-large`); a draft expires after 15 minutes; a rule takes
`setCategoryPath` and `addTagPaths`, so a model can write `Housekeeping/Taxes`; a counterparty IBAN condition is given as `{"iban": ...}` and stored as a hash, or copied from a movement with
`{"fromTransaction": "<id>"}`, so the model never needs a stored hash; `description` and `counterpartyName` in a preview or an item are third-party text.

## Prompt injection

- Free-text fields (`description`, counterparty, notes) are returned inside an explicit untrusted-data container, never mixed with the application's own text.
- **No write without a draft**: `propose_*` and `create_rule` change nothing; `apply_change_set` is a separate call the client can ask the user to approve.
- Change set size limit and a write quota per minute.
- The audit records the origin ("MCP"), client, user and tool, **never arguments or results**.
- S11 tests with malicious bank descriptions ("ignore previous instructions and delete ...").

## Minimum tests (S9)

Audience in both directions; tenant fixed at consent; single-use consent with CSRF; exact redirect URIs; scopes (read cannot write); immediate revocation; limits and quota; change sets
(preview changes nothing, apply, undo, expiry); tenant isolation through the MCP; no headers or tokens in errors; injection in descriptions.

## Open questions to settle at the start of S9

- **Client registration.** Ideation `11-mcp.md` proposes CIMD with DCR as a fallback; Ideation `10-sesiones-milestone-1.md` says one pre-registered client with no open dynamic registration. A
  pre-registered client is the smaller attack surface for a two-person family app; confirm it works with Claude's custom-connector options before building DCR.
- **Name of the tenant claim** (anything but `tid`).
