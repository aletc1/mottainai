#!/bin/sh
# Starts a Container Apps Job and waits for it to finish. Neither a laptop nor a GitHub runner can reach the private database, so the
# work that needs it (the database roles, the migrations) runs as a job inside the VNet.
#
# usage: run-job.sh <job-name> [image]
#   image  optional: set it as the job's image before starting (caj-migrate runs the image that is about to be deployed)
# Needs az logged in (locally, or azure/login in CI) and AZURE_RESOURCE_GROUP.
set -eu

: "${AZURE_RESOURCE_GROUP:?AZURE_RESOURCE_GROUP is not set}"
job="${1:?usage: run-job.sh <job-name> [image]}"
image="${2:-}"

if [ -n "$image" ]; then
  echo "Setting the image of $job"
  az containerapp job update --resource-group "$AZURE_RESOURCE_GROUP" --name "$job" --image "$image" --output none
fi

echo "Starting job $job"
execution=$(az containerapp job start --resource-group "$AZURE_RESOURCE_GROUP" --name "$job" --query name --output tsv)

# Poll for up to 10 minutes (the longest replica timeout of the jobs).
attempt=0
while [ "$attempt" -lt 120 ]; do
  status=$(az containerapp job execution show --resource-group "$AZURE_RESOURCE_GROUP" --name "$job" \
    --job-execution-name "$execution" --query properties.status --output tsv)
  case "$status" in
    Succeeded)
      echo "Job execution $execution succeeded"
      exit 0
      ;;
    Failed|Stopped|Degraded)
      echo "Job execution $execution ended with status $status. Logs:" >&2
      echo "  az containerapp job logs show -g $AZURE_RESOURCE_GROUP -n $job --container $(az containerapp job show -g "$AZURE_RESOURCE_GROUP" -n "$job" --query 'properties.template.containers[0].name' -o tsv) --execution $execution" >&2
      exit 1
      ;;
  esac
  attempt=$((attempt + 1))
  sleep 5
done

echo "Job execution $execution did not finish in 10 minutes (last status: $status)" >&2
exit 1
