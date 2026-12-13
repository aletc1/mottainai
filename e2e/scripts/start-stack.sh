#!/bin/sh
# Starts everything the end-to-end tests run against, then becomes the web application (Playwright waits for it and stops it at the end).
#   1. the throwaway PostgreSQL and the mock OIDC provider (docker compose)
#   2. the migrations (the same `migrate` verb the pipeline runs)
#   3. the SPA build, served by the application itself like in production
#   4. the application, pointed at the mock provider
set -eu
cd "$(dirname "$0")/.."
root="$(cd .. && pwd)"

docker compose -f compose.yaml up -d --wait postgres oidc

# The fake Enable Banking (and its bank page): killed when this script, which becomes the web application, ends.
node scripts/fake-enable-banking.mjs &
echo $! > .fake-enable-banking.pid

until curl -fsS http://localhost:8099/google/.well-known/openid-configuration >/dev/null 2>&1; do sleep 1; done

export ConnectionStrings__mottainaidb="Host=localhost;Port=55433;Username=postgres;Password=e2e-only-throwaway;Database=mottainai"
dotnet run --project "$root/src/Mottainai.Web" --no-launch-profile -- migrate

npm --prefix "$root/web" run build

# The IBAN hashing key the application requires: generated for this run only (32 random bytes, base64), so no key is ever committed.
Iban__HmacKey="$(openssl rand -base64 32)"
export Iban__HmacKey
export ASPNETCORE_ENVIRONMENT=Production
export ASPNETCORE_URLS="http://localhost:5381"
export ASPNETCORE_WEBROOT="$root/web/dist"
export Auth__PublicOrigin="http://localhost:5381"
export Auth__AllowInsecureProviders=true
export Auth__Google__ClientId=mottainai-e2e
export Auth__Google__ClientSecret=e2e-only-throwaway
export Auth__Google__Authority="http://localhost:8099/google"
export Auth__Microsoft__ClientId=mottainai-e2e
export Auth__Microsoft__ClientSecret=e2e-only-throwaway
export Auth__Microsoft__Authority="http://localhost:8099/microsoft"
export Auth__PlatformAdminEmails__0="admin@e2e.test"
# The specs open pages and call the API in quick succession from one address, and the bank and bulk limits are meant for a family clicking, not a test: lift the API windows.
export RateLimits__ApiWritePerMinute=100000
export RateLimits__BankOperationsPerMinute=100000
export RateLimits__BulkChangesPerMinute=100000
export RateLimits__ConsentPerMinute=100000
export RateLimits__SessionChecksPerMinute=100000
# Several specs sign users in and out within a minute from the one test address.
export Auth__AuthRequestsPerMinute=2000
# S6: connectors use a key in a throwaway folder (never Key Vault) and talk to the fake Enable Banking; the sandbox application it describes is allowed.
EnableBanking__LocalKeys__Path="$(mktemp -d)"
export EnableBanking__LocalKeys__Path
export EnableBanking__BaseUrl="http://127.0.0.1:5382/"
export Banking__AllowSandboxConnectors=true
# The e2e specs start every sync themselves: a scheduled window must not fire in the middle of one. Set Sync__Enabled=true (with Sync__TimeZone and Sync__Windows__0) to smoke-test the real scheduler by hand (docs/sync.md section 7).
export Sync__Enabled="${Sync__Enabled:-false}"
exec dotnet run --project "$root/src/Mottainai.Web" --no-launch-profile --no-build
