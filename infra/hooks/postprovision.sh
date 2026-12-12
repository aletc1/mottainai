#!/bin/sh
# azd postprovision hook: starts caj-dbinit and waits for it, so that the application's PostgreSQL role and the database group roles
# exist before the migrations and the application image. The job is idempotent. Needs az logged in (locally, or azure/login in CI).
#
# The EF Core migrations are not run from here: they need the application image, which does not exist yet on the first deployment.
# deploy.yml publishes the image, runs caj-migrate with it (run-job.sh) and only then deploys it.
set -eu

: "${DBINIT_JOB_NAME:?DBINIT_JOB_NAME is not set (azd provision did not export the outputs)}"

exec sh "$(dirname "$0")/run-job.sh" "$DBINIT_JOB_NAME"
