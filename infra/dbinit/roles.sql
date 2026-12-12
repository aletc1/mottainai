-- Database roles of the application (docs/decisions/0004-migrations-and-database-roles.md). Run by caj-dbinit as the database
-- administrator, connected to the application database, and by the integration tests against a throwaway PostgreSQL. Idempotent.
--
-- psql variables:
--   migrator  the login role that runs the migrations (in Azure, the identity of caj-dbinit/caj-migrate)
--   app_role  the login role of the web application (in Azure, its managed identity)
--
-- Two NOLOGIN group roles, so no SQL names an environment-specific role:
--   mottainai_owner  owns every table (migrations run as it, through SET ROLE) and is the only role allowed to create objects
--   mottainai_app    the application: data manipulation only, no DDL, never the owner. Because the application does not own the tables,
--                    row-level security added in M2 will bind it (a table owner is exempt from it).
\set ON_ERROR_STOP on

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = 'mottainai_owner') THEN
    CREATE ROLE mottainai_owner NOLOGIN;
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = 'mottainai_app') THEN
    CREATE ROLE mottainai_app NOLOGIN;
  END IF;
END
$$;

GRANT mottainai_owner TO :"migrator";
GRANT mottainai_app TO :"app_role";

REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE, CREATE ON SCHEMA public TO mottainai_owner;
GRANT USAGE ON SCHEMA public TO mottainai_app;

-- Tables and sequences that the owner creates from now on are readable and writable by the application. The tables where that is too
-- much (the migration history, the MCC map, the audit log) are narrowed after every migration, in the migrate step
-- (AppRoleGrants), because they do not exist yet when this script runs.
ALTER DEFAULT PRIVILEGES FOR ROLE mottainai_owner IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO mottainai_app;
ALTER DEFAULT PRIVILEGES FOR ROLE mottainai_owner IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO mottainai_app;
