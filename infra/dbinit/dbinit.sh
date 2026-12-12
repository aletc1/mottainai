#!/bin/sh
# Runs inside caj-dbinit, which lives in the VNet (the only place that can reach the private database). It signs in as the
# dbadmin identity (a PostgreSQL Entra admin) and makes sure the application's role exists, with no privileges beyond
# connecting to its own database. Idempotent: every run leaves the same state.
#
# It also creates the two group roles of the database (mottainai_owner for the migrations, mottainai_app for the application) from
# roles.sql, which arrives in ROLES_SQL. The EF Core migrations themselves run in caj-migrate, for the same reason: neither a laptop
# nor a GitHub runner can reach the database.
set -eu

: "${PGHOST:?}" "${DBADMIN_NAME:?}" "${DBADMIN_CLIENT_ID:?}" "${APP_ROLE_NAME:?}" "${APP_OBJECT_ID:?}" "${DATABASE_NAME:?}" "${ROLES_SQL:?}"

# Token for the identity of this job, from the endpoint that Container Apps injects. Never printed.
response=$(wget -qO- --header="X-IDENTITY-HEADER: ${IDENTITY_HEADER}" \
  "${IDENTITY_ENDPOINT}?api-version=2019-08-01&resource=https%3A%2F%2Fossrdbms-aad.database.windows.net&client_id=${DBADMIN_CLIENT_ID}")
token=$(printf '%s' "$response" | sed -n 's/.*"access_token" *: *"\([^"]*\)".*/\1/p')
if [ -z "$token" ]; then
  echo "dbinit: could not get a token for the identity" >&2
  exit 1
fi

export PGPASSWORD="$token"
export PGSSLMODE=verify-full
export PGSSLROOTCERT=system

# pgaadauth_create_principal_with_oid must be run in the postgres database. Role name and object id arrive as psql
# variables, so they are quoted by psql and never concatenated into SQL.
psql --no-psqlrc --set=ON_ERROR_STOP=1 --host="$PGHOST" --username="$DBADMIN_NAME" --dbname=postgres \
  --set=role="$APP_ROLE_NAME" --set=oid="$APP_OBJECT_ID" --set=db="$DATABASE_NAME" <<'SQL'
-- Plain (non-admin) role mapped to the app's managed identity. Created once.
SELECT pg_catalog.pgaadauth_create_principal_with_oid(:'role', :'oid', 'service', false, false)
WHERE NOT EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = :'role');

-- Only the roles that are meant to connect may connect. PUBLIC can by default.
REVOKE CONNECT ON DATABASE :"db" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"db" TO :"role";
SQL

# The group roles and their privileges live in the application database, so this runs connected to it.
printf '%s\n' "$ROLES_SQL" | psql --no-psqlrc --set=ON_ERROR_STOP=1 --host="$PGHOST" --username="$DBADMIN_NAME" --dbname="$DATABASE_NAME" \
  --set=migrator="$DBADMIN_NAME" --set=app_role="$APP_ROLE_NAME" --file=-

echo "dbinit: done"
