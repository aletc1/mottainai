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

# The fake market data sources (INV-1): Yahoo, Finnhub, the ECB, OpenFIGI, Xetra, Wikidata and Wikipedia, all invented, on one port.
node scripts/fake-market.mjs &
echo $! > .fake-market.pid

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
export RateLimits__MarketLookupsPerMinute=100000
export RateLimits__SessionChecksPerMinute=100000
# Several specs sign users in and out within a minute from the one test address.
export Auth__AuthRequestsPerMinute=2000
# S6: connectors use a key in a throwaway folder (never Key Vault) and talk to the fake Enable Banking; the sandbox application it describes is allowed.
EnableBanking__LocalKeys__Path="$(mktemp -d)"
export EnableBanking__LocalKeys__Path
export EnableBanking__BaseUrl="http://127.0.0.1:5382/"
export Banking__AllowSandboxConnectors=true
# INV-1: every market source is the fake (no request leaves this machine). The worker runs what the administrator queues; the scheduler stays off so no window fires in the middle of a spec.
# The key is a throwaway for the fake Finnhub, never a real one. Rates are lifted so the specs do not wait on the pacing of the real sources.
export Market__SchedulerEnabled=false
export Market__WorkerEnabled=true
export Market__PollInterval=00:00:02
export Market__Finnhub__ApiKey=e2e-only-throwaway
for source in yahoo finnhub fmp ecb openfigi xetra frankfurt wikipedia; do export "Market__Sources__${source}__RequestsPerMinute=6000"; done
export Market__Sources__yahoo__BaseUrl="http://127.0.0.1:5383/yahoo/"
export Market__Sources__yahoo__CookieUrl="http://127.0.0.1:5383/yahoo-cookie"
export Market__Sources__finnhub__BaseUrl="http://127.0.0.1:5383/finnhub/"
export Market__Sources__ecb__BaseUrl="http://127.0.0.1:5383/ecb/"
export Market__Sources__openfigi__BaseUrl="http://127.0.0.1:5383/openfigi/"
export Market__Sources__xetra__CsvUrl="http://127.0.0.1:5383/xetra/instruments.csv"
export Market__Sources__frankfurt__CsvUrl="http://127.0.0.1:5383/frankfurt/instruments.csv"
export Market__Sources__wikipedia__WikidataUrl="http://127.0.0.1:5383/wikidata/"
export Market__Sources__wikipedia__ArticleUrl="http://127.0.0.1:5383/wiki-{language}/"
# The e2e specs start every sync themselves: a scheduled window must not fire in the middle of one. Set Sync__Enabled=true (with Sync__TimeZone and Sync__Windows__0) to smoke-test the real scheduler by hand (docs/sync.md section 7).
export Sync__Enabled="${Sync__Enabled:-false}"
# INV-5: the SEC is the fake too. The contact is a throwaway that carries a mailbox, as the real one must; the data and archive hosts are the two prefixes of the fake.
export Market__Sec__UserAgent="Mottainai e2e (e2e@example.test)"
export Market__Sec__DataBaseUrl="http://127.0.0.1:5383/sec-data"
export Market__Sec__ArchivesBaseUrl="http://127.0.0.1:5383/sec-archives"
export Market__Sources__sec__RequestsPerMinute=6000
# INV-4: the fundamentals lane is called "yahoo-fundamentals" (a hyphen is not valid in a shell variable name, so these go through env).
exec env \
  "Market__Sources__xbrl-org__BaseUrl=http://127.0.0.1:5383/xbrl/" \
  "Market__Sources__xbrl-org__RequestsPerMinute=6000" \
  "Market__Sources__yahoo-fundamentals__RequestsPerMinute=6000" \
  "Market__Sources__yahoo-fundamentals__BaseUrl=http://127.0.0.1:5383/yahoo/" \
  "Market__Sources__yahoo-fundamentals__CookieUrl=http://127.0.0.1:5383/yahoo-cookie" \
  dotnet run --project "$root/src/Mottainai.Web" --no-launch-profile --no-build
