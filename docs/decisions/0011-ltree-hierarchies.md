# 0011 · Category and tag hierarchies with ltree

**Status:** accepted (S8).

## Context

A family wants *Housekeeping › Salary* and *Housekeeping › Taxes*, a total for *Housekeeping* that is the sum of its subtree, and to move, merge and archive nodes without losing history. S3 had two
levels (`categories.parent_id`). Tags need the same structure. Queries over "a node and everything below it" must be easy, and a move must keep every descendant consistent.

## Options

- **Adjacency list only** (`parent_id`). Simple, but every subtree query needs a recursive query.
- **ltree materialised path** next to `parent_id`. Chosen.
- **Closure table.** Extra rows to maintain on every move; no gain at this size.

## Decision

- `categories` and `tags` have `parent_id` (composite foreign key with `tenant_id`, as every reference) **and** `path ltree NOT NULL` with a GiST index. The path is the ids of the ancestors and of the
  node, as hex without dashes (`0192...e1.0192...7a`). **Labels are ids, never names**: an ltree label cannot hold spaces or accents, and a rename must not rewrite anything. A move rewrites the paths
  of the subtree in one `SaveChanges`.
- `Category.Path` is a `string` in Domain; Infrastructure maps it to `ltree` with a value converter. `LTree` belongs to the Npgsql provider, so Application never sees it.
- **Subtrees are resolved in memory.** A family's tree has a few hundred nodes (the limit is 5,000). `TreeIndex` loads it, gives a node's descendants by path prefix and Application filters with
  `ids.Contains(...)`. Raw SQL and `FromSql` on tenant data are banned (invariant 6), so the operators of ltree (`<@`) are not used by the application; the column and its index are validated storage and
  ready for SQL reporting (S10) and for tests, which check every path with `<@`.
- Names are unique among siblings: a unique index on `(tenant_id, parent_id, name)` with `NULLS NOT DISTINCT` (two roots cannot share a name either; PostgreSQL 15+). Case-insensitivity is checked by
  the service.
- `nature` is nullable and means "inherit the parent's". `kind` is always the kind of the root of the tree; a moved subtree takes the kind of its new tree.
- The system nodes (`internal_transfer`, `savings_investments`, `refunds`, `uncategorised`) can be renamed and can have children, never moved, merged away or archived.
- Depth is limited to 8 levels and a family to 5,000 nodes per tree.

## Operations that need the administrator

`CREATE EXTENSION ltree` needs `CREATE` on the database, which the migration role (`mottainai_owner`) does not have, and Azure Database for PostgreSQL refuses it until the extension is in
`azure.extensions`. So:

- `infra/modules/postgres.bicep` sets `azure.extensions = LTREE`;
- `infra/dbinit/roles.sql` (run by `caj-dbinit` as the administrator, and by the integration tests) runs `CREATE EXTENSION IF NOT EXISTS ltree`;
- the migration's own `CREATE EXTENSION IF NOT EXISTS` then finds it and does nothing.

## Migration

`S8Classification` is additive (the previous revision keeps serving while it runs). `path` is added nullable, filled with a recursive query, then made `NOT NULL`. A `BEFORE INSERT` trigger fills
the path of a category that the previous revision inserts without one (`CreateTenant`); a later migration drops it. A child whose nature equals its parent's becomes `NULL` (inherit); `key`
becomes nullable (nodes a person creates have none). No classification is lost: `Manual` rows become `manual_locked`, and rows with a category and no source become `System`.

## Consequences

- A subtree query in the application is one load of the family's tree plus an `IN` list; fine at this size, and a move is atomic.
- A future SQL report can use `path <@ ...` and the GiST index without a recursive query.
- The extension is one more thing `azd provision` configures; `docs/infra.md` says so.
