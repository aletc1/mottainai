#!/bin/sh
# azd postprovision hook: starts caj-dbinit and waits for it, so that the application's PostgreSQL role exists before the
# application image is deployed. The job is idempotent. Needs az logged in (locally, or azure/login in CI).
#
# S3: the EF Core migrations will run from here too (same job image approach), because the database is private and
# only something inside the VNet can reach it. Add them AFTER the dbinit execution succeeds.
set -eu

: "${AZURE_RESOURCE_GROUP:?AZURE_RESOURCE_GROUP is not set}"
: "${DBINIT_JOB_NAME:?DBINIT_JOB_NAME is not set (azd provision did not export the outputs)}"

echo "Starting job $DBINIT_JOB_NAME"
execution=$(az containerapp job start --resource-group "$AZURE_RESOURCE_GROUP" --name "$DBINIT_JOB_NAME" --query name --output tsv)

# Poll for up to 5 minutes.
attempt=0
while [ "$attempt" -lt 60 ]; do
  status=$(az containerapp job execution show --resource-group "$AZURE_RESOURCE_GROUP" --name "$DBINIT_JOB_NAME" \
    --job-execution-name "$execution" --query properties.status --output tsv)
  case "$status" in
    Succeeded)
      echo "Job execution $execution succeeded"
      exit 0
      ;;
    Failed|Stopped|Degraded)
      echo "Job execution $execution ended with status $status. Logs:" >&2
      echo "  az containerapp job logs show -g $AZURE_RESOURCE_GROUP -n $DBINIT_JOB_NAME --container dbinit --execution $execution" >&2
      exit 1
      ;;
  esac
  attempt=$((attempt + 1))
  sleep 5
done

echo "Job execution $execution did not finish in 5 minutes (last status: $status)" >&2
exit 1
