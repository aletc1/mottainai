# Azure infrastructure and deployment (S2)

One production environment ("prod") in one resource group, defined as Bicep in [`infra/`](../infra), deployed with the
Azure Developer CLI (`azd`) and, on every push to `main`, by GitHub Actions. The Aspire AppHost is for local development
only: `infra/` and the root `Dockerfile` are the source of truth for Azure.

> **Status:** deployed once from a developer machine on 2026-12-11 and reachable on its public hostname through the shared
> Front Door (`/api/health` healthy with PostgreSQL connected). The pipeline has deployed `main` successfully (two runs on 2026-12-11, smoke test included). See
> the [state of the first deployment](#state-of-the-first-deployment) at the end, including what differed from the design.
> **S3 added** `caj-migrate`, the database group roles and the Key Vault key for IBAN hashing (sections 3, 5, 6 and 10); none of that has run in Azure yet.
> **S4 added** the Key Vault key `dataprotection` (created by hand), the `Auth__PublicOrigin` setting and the sign-in secrets (sections 6 and 12); the provider registrations and
> secrets are manual and **not done yet**: until they are, the app starts but nobody can sign in.

## 1. What is deployed

```
                       Internet
                          │ HTTPS only (managed certificate, HSTS)
                          ▼
        ┌──────────────────────── VNet 10.40.0.0/16 ────────────────────────────────────┐
        │  snet-aca 10.40.0.0/23 (delegated to Container Apps)                          │
        │   ┌───────────────── Container Apps environment (workload profiles) ───────┐  │
        │   │  ca-web  (API + SPA, 1..2 replicas)   caj-dbinit (manual job)          │  │
        │   └───────┬───────────────────────────────────────────┬────────────────────┘  │
        │           │ Entra token (managed identity)            │ service endpoint      │
        │  snet-psql 10.40.2.0/27 (delegated to PostgreSQL)     │                       │
        │   ┌───────▼──────────────────────┐                    │                       │
        │   │ PostgreSQL Flexible (private)│  private DNS zone  │                       │
        │   └──────────────────────────────┘                    │                       │
        └────────────────────────────────────────────────────────┼───────────────────────┘
                                                                 ▼
   Key Vault (RBAC, network: deny all but snet-aca)    ACR (images)    App Insights + Log Analytics
```

| Resource | Name | Notes |
|---|---|---|
| Resource group | `rg-mottainai-prod` | Created by the bootstrap script, not by Bicep, so CI needs no rights on the subscription |
| Log Analytics | `log-mottainai-prod` | 30 days, daily cap 1 GB |
| Application Insights | `appi-mottainai-prod` | Workspace-based. **Local authentication disabled**: telemetry needs an Entra token |
| Virtual network | `vnet-mottainai-prod` | `snet-aca` (/23) and `snet-psql` (/27); no NAT gateway, firewall or private endpoint |
| Private DNS zone | `psql-mottainai-prod-<sfx>.private.postgres.database.azure.com` | Linked to the VNet |
| Identity (app) | `id-mottainai-web-prod` | What `ca-web` runs as. Not a database administrator |
| Identity (database bootstrap) | `id-mottainai-dbadmin-prod` | Only used by `caj-dbinit`; a PostgreSQL Entra administrator |
| Identity (CI) | `id-mottainai-github-prod` | What GitHub Actions signs in as (OIDC) |
| Container Registry | `crmottainaiprod<sfx>` | Basic, admin user off, anonymous pull off |
| Container Apps environment | `cae-mottainai-prod` | Workload profiles, Consumption profile only, in `snet-aca`, external ingress |
| Container App | `ca-web` | 0.5 vCPU / 1 GiB, **min 1** / max 2 replicas, port 8080, HTTP redirected to HTTPS |
| Container Apps Job | `caj-dbinit` | Manual trigger, runs after every provision: creates the app's database role and the group roles (section 5) |
| Container Apps Job | `caj-migrate` | Manual trigger, run by the pipeline with the new image before it is deployed: applies the EF Core migrations (section 5) |
| PostgreSQL Flexible Server | `psql-mottainai-prod-<sfx>` | Burstable B1ms, PostgreSQL 17, 32 GiB, **private access**, **Entra authentication only**, PITR 14 days, no geo-redundancy, no HA |
| Key Vault | `kv-mottainai-<sfx>` | RBAC, soft delete 90 days, purge protection |
| Budget | `budget-mottainai-prod` | Monthly, on the resource group; alerts at 80 % actual and 100 % forecast |

`<sfx>` is six characters derived from the subscription and resource group ids, so the globally unique names are stable
and reproducible. Every resource has the tags `app=mottainai`, `env=prod`, `owner=<person>` (and `azd-env-name`). The
Container Apps platform also creates a managed resource group `ME_…` for the environment's load balancer and public IPs.

Why `minReplicas = 1` and no `caj-sync`: the S6 import worker and the S7 sync scheduler run inside `ca-web`, so the app must stay alive for its
schedules to fire ([architecture.md](architecture.md)).

## 2. Security model

| Area | How |
|---|---|
| Database not reachable from the internet | Flexible Server with VNet integration (delegated subnet + private DNS zone). There is **no public endpoint and no firewall**: the API even refuses to create firewall rules on such a server. The "allow all Azure IPs" rule that Aspire's default provisioning adds does not exist |
| No database password | `passwordAuth = Disabled`. The app gets an Entra access token for its managed identity and uses it as the password (`Aspire.Azure.Npgsql`) |
| Least privilege in the database | Entra administrators are the owner (the group `grp-mottainai-pg-admins`, or the owner's user when the tenant does not let you create groups) and the `dbadmin` identity. The app's role is a member of `mottainai_app` (data rights only, section 5); it owns nothing and cannot create objects |
| No secrets in the container | `ca-web` has no secrets block. Its environment holds the database host and role name, the identity's client id and the Application Insights connection string, none of which is a credential |
| Registry | Pull with the app identity (`AcrPull`); push with `AcrPush` for the person running `azd` and for the CI identity |
| Transport | `allowInsecure = false` (the ingress redirects HTTP to HTTPS), managed certificate, HSTS (1 year, no `includeSubDomains`, no preload) added by the app behind the ingress |
| Telemetry | Only the Azure Monitor exporter is added, so the existing filters (health probes) and the `/banking/callback` query redaction stay the only instrumentation |

### Roles (all assigned in Bicep, each on one resource)

| Identity | Role | On | Why |
|---|---|---|---|
| app | `AcrPull` | registry | pull images |
| app | `Key Vault Crypto User` | Key Vault | S4: wrap and unwrap the Data Protection keys with the `dataprotection` key (same role as the S5/S6 JWT signing; no new role) |
| app | `Key Vault Secrets User` | Key Vault | S3/S4: read the `Iban--` and `Auth--` secrets |
| app | `Key Vault Certificates Officer` | Key Vault | S5: create, import and delete the certificate `eb-<connector id>` of each connector, whose non-exportable key signs the Enable Banking JWTs (section 6) |
| app | `Monitoring Metrics Publisher` | Application Insights | needed because local authentication is off (one role more than the original list) |
| CI and the person running `azd` | `AcrPush` | registry | push the image |

`Crypto User` can sign but not create keys. S5 decided how the app gets one key per connector: it creates a Key Vault
**certificate** with a non-exportable key, which needs `Certificates Officer` (certificates only: it cannot create keys or
read secrets by itself) in addition to `Crypto User`, which does the signing. A custom role would be tighter but is one more
role definition to own; the built-in one is enough while the vault holds nothing else sensitive to certificates.

### Who can deploy (read this)

The CI identity is **deploy authority**: whoever can push to `main` can get code deployed that runs as the app identity (by merging the
release pull request, or by a manual run). It is
protected by:

- the GitHub environment `prod`, which only accepts the `main` branch, and the OIDC federated credential, which only
  accepts jobs of that environment (pull requests and forks cannot sign in; they run a workflow without any secret);
- a custom role, *Mottainai deployer*, equal to Contributor on the resource group **minus writing federated credentials**
  (otherwise a compromised pipeline could add a credential to an identity and sign in as it from anywhere);
- a conditioned *Role Based Access Control Administrator* that can only assign `AcrPull`, `Crypto User`, `Secrets User`,
  `Certificates Officer` and `Metrics Publisher` to the app identity and `AcrPush` to itself;
- protecting `main` and reviewing changes to `infra/` and `.github/` like code that runs in production.

It cannot be made smaller than that without breaking the deployment: the Bicep needs to assign the identity to the app and
to manage the PostgreSQL administrators.

## 3. Deploy from scratch

Prerequisites: `az`, `azd`, `gh` and Docker, with `az login` and `gh auth login` done by a person who is **Owner of the
subscription** (and may create Entra groups, or use `POSTGRES_ADMIN_TYPE=User`). `azd` keeps its own login: run
`azd auth login`, or `azd config set auth.useAzCliAuth true` to reuse the `az` one (without either, `azd --no-prompt` waits
silently). Everything below uses placeholders; the real values (owner, e-mail, domain)
live in your shell and in the azd and GitHub environments, never in the repository (it is public).

1. **Bootstrap (once).** Creates the resource group, the identities, the Entra group, the federated credential, the CI roles
   and the GitHub environment `prod` with its values.

   ```bash
   OWNER_TAG="<name>" BUDGET_ALERT_EMAIL="<email>" BUDGET_AMOUNT=80 infra/bootstrap/bootstrap.sh
   ```

   It prints the next commands. By default the PostgreSQL administrator is a new Entra group, `grp-mottainai-pg-admins`
   (you as owner and member); if a group with that name already exists it stops: check who owns it and who is in it, then
   pass `POSTGRES_ADMIN_OBJECT_ID=<id>`. If your tenant does not let you create groups, add `POSTGRES_ADMIN_TYPE=User` and
   you become the administrator directly; switching to a group later is a change of the three `POSTGRES_ADMIN_*` values.

2. **First deployment from your machine** (`azd up` = `provision` + `deploy`):

   ```bash
   azd env new prod --subscription <subscription-id> --location spaincentral
   azd env set AZURE_RESOURCE_GROUP rg-mottainai-prod
   azd env set OWNER_TAG "<name>"
   azd env set BUDGET_ALERT_EMAIL "<email>"
   azd env set POSTGRES_ADMIN_OBJECT_ID <object-id>
   azd env set POSTGRES_ADMIN_NAME "<group name or your user principal name>"
   azd env set POSTGRES_ADMIN_TYPE <Group|User>
   azd env set CI_PRINCIPAL_ID <ci-identity-principal-id>   # lets the first CI run push without waiting for propagation
   azd up
   ```

   `provision` applies `infra/` and then the `postprovision` hook runs `caj-dbinit`, which creates the app's database role and the
   database group roles; `deploy` builds the root `Dockerfile`, pushes the image and updates `ca-web`. **From S3 on, run step 3
   before the first deployment of an image that includes S3**, and run the migrations by hand (section 5) in a plain `azd up`: it
   has no step between publish and deploy.

3. **IBAN hashing key (once, before the first S3 deployment).** The application refuses to start without it. The vault's data
   plane is closed to laptops and CI, so the script creates the secret through ARM, generated in your shell and never printed; it
   refuses to overwrite an existing one (a new key changes every IBAN hash: [0003](decisions/0003-iban-hashing.md)).

   ```bash
   KEY_VAULT_NAME=$(azd env get-value KEY_VAULT_NAME) AZURE_RESOURCE_GROUP=$(azd env get-value AZURE_RESOURCE_GROUP) infra/keyvault/create-iban-key.sh
   ```

   Needs a role on the vault's control plane (the subscription Owner has it). **Verified (2026-12-12, `kv-mottainai-<sfx>`):** ARM creates the secret even though the vault's network ACL
   denies everything (`bypass: None`), and a second run refuses to overwrite it. If ARM ever refuses, add a temporary IP rule as section 6 describes, run
   `az keyvault secret set --vault-name <vault> --name Iban--HmacKey --value "$(openssl rand -base64 32)"`, and remove the rule. Without the secret the new revision never becomes
   ready, so `azd deploy` fails and the previous revision keeps serving.

4. **Custom domain** (section 4).

5. **From now on** a deployment happens only when a release is cut ([Releasing](#releasing)). Every push to `main` runs
   [`deploy.yml`](../.github/workflows/deploy.yml), whose job `release` (Release Please) opens or updates the release pull request;
   nothing is deployed. Merging that pull request creates the tag and the GitHub release in the same run, and then the deployment
   runs: the same checks as a pull request, `azd provision`, publish the image, run `caj-migrate` with it, `azd deploy` the same
   image, and a smoke test (health with PostgreSQL, the SPA, HSTS, HTTP redirect). A manual run (`workflow_dispatch`) redeploys
   `main` as it is, without a release.

   The checks are **not run twice**: the job `tested` skips them when the push is the squash merge of a pull request whose branch
   already contained everything that was on `main` and whose last CI run succeeded, because then the merged code is byte for byte
   the code that was tested. The release pull request is opened with the workflow token, which never starts other workflows, so
   it has no CI run of its own; but it changes only `CHANGELOG.md`, `version.txt` and `.release-please-manifest.json`, so for a
   commit that changes nothing else the job applies the same check to the commit before it (the last pull request merged). The
   checks run for a release only if that one was not tested (`main` moved, CI unfinished or failed); they also run for a manual
   run, and whenever anything in that check errors. The ruleset on `main` does not require status checks, so a pull request can be
   merged with red or unfinished CI; this gate is what stops that code from being deployed untested.

### Releasing

- **Ship**: review the open pull request titled `chore: publicar la versión X.Y.Z` (its body is the changelog built from the
  Conventional Commits: `feat` → *Funcionalidades*, `fix`/`perf`/`revert` → *Correcciones*; `docs`, `test`, `build`, `ci`,
  `refactor`, `chore` and `style` stay out) and squash-merge it. That is the deployment. Not merging it means production keeps
  the last release however many pull requests land on `main`.
- **Version**: 0.x while M1 is open (a `feat` bumps the minor, a `fix` the patch). To force a version, put a `Release-As: 1.0.0`
  footer in a commit on `main`. `version.txt` and `CHANGELOG.md` are maintained by Release Please; do not edit them by hand.
- **Hotfix**: merge the fix as a normal pull request, then merge the release pull request.
- **Configuration**: `release-please-config.json` and `.release-please-manifest.json` at the root.
- **Why it is one run and not a tag-triggered deployment**: the `prod` environment only accepts the `main` branch (a job on a tag
  is refused), and a tag or release created with the workflow token does not start another workflow.
- **Repository setting it depends on** (manual, once): Settings → Actions → General → Workflow permissions → *Allow GitHub Actions to
  create and approve pull requests* (`gh api -X PUT repos/aletc1/mottainai/actions/permissions/workflow -f default_workflow_permissions=read -F can_approve_pull_request_reviews=true`).
  Without it the `release` job fails and nothing is deployed. Trade-off: Actions could also approve pull requests; the ruleset on `main`
  requires no approvals, and the job `release` is the only one with write permissions.

## 4. Public hostname: through the shared Front Door

Users reach the app on a hostname of the organisation's domain, served by an **existing, shared Azure Front Door profile**
(Standard) that already fronts other sites. The Front Door resources and the DNS records live in the resource groups of that
shared environment, outside the Mottainai resource group, so they are created by a script run by a person, not by the pipeline:
[`infra/frontdoor/add-site.sh`](../infra/frontdoor/add-site.sh). It only adds resources and is idempotent.

```bash
AFD_PROFILE=<profile> AFD_RESOURCE_GROUP=<its group> DNS_ZONE=<zone> DNS_RESOURCE_GROUP=<its group> \
HOSTNAME=<host>.<zone> ORIGIN_HOST=$(azd env get-value WEB_FQDN) infra/frontdoor/add-site.sh
gh variable set PUBLIC_HOSTNAME --env prod --body <host>.<zone>      # the deploy smoke test checks this name too
```

What it creates: an endpoint; an origin group with a HEAD `/` health probe over HTTPS (so the probe never runs the database
check); the origin (the `ca-web` address, same host header, certificate name checked); the custom domain with a **managed
certificate** validated by a `_dnsauth` TXT record; a route for `/*` that redirects HTTP to HTTPS, talks HTTPS only to the
origin and has **no cache configuration** (so `/api` is never cached); a WAF policy (Detection, no rules) and its security
policy; and in the Azure DNS zone the `CNAME <host>` to the endpoint and the TXT. The default `azurefd.net` name is disabled.

Rules that protect the redirects of the bank and of the sign-in providers (`/banking/callback` and `/auth/callback/{google|microsoft}` carry a
one-time authorisation code and the `state` in their query string):

- do **not** enable the Front Door **access log** on that profile, and do not add WAF rules that match `/banking/callback` or `/auth/callback/*`:
  both would record the full URL. (The profile only sends the WAF log to Sentinel; WAF logs include the URL of a matched
  request.)
- keep the route without caching, and keep the route's forwarding protocol HTTPS-only.

Through the Front Door the app still sees HTTPS (`X-Forwarded-Proto`), so HSTS is passed through. The `ca-web` address on
`*.azurecontainerapps.io` keeps answering directly (the ingress is public). S11 sets `FRONTDOOR_ID` (below) so that the client address is only trusted from our
Front Door; refusing every request without the right id (the origin lock) is a separate, later step.

Set the Front Door id once, as a GitHub environment variable (an identifier, not a secret; the deploy puts it on `ca-web` as `Hosting__FrontDoorId`):

```bash
gh variable set FRONTDOOR_ID --env prod --body "$(az afd profile show -g <profile resource group> --profile-name <profile> --query frontDoorId -o tsv)"
```

Roll back by deleting the route, origin, origin group, custom domain, endpoint, security policy and WAF policy it created, and
the two DNS records.

**Alternative, not used:** binding the domain on Container Apps itself with a free managed certificate (`CUSTOM_DOMAIN` in the
azd environment and the GitHub variable, `CNAME` to `WEB_FQDN` and `TXT asuid.<host>` = `CUSTOM_DOMAIN_VERIFICATION_ID`). The
Bicep still supports it; leave `CUSTOM_DOMAIN` empty when the Front Door is used, or the next provision would try to bind a
name that does not point at the app.

The hostname is also what the sign-in providers redirect back to: the pipeline passes it to the app as `Auth__PublicOrigin`
(`https://<PUBLIC_HOSTNAME>`, from the azd environment variable `PUBLIC_HOSTNAME`, section 12). Behind the Front Door the app sees the `ca-web` host,
so it does not trust a forwarded host for the `redirect_uri`.

Register `https://<host>.<zone>/banking/callback` as the redirect URL of each connector in the Enable Banking Control Panel (the connector wizard shows it, S6). The local
`https://localhost:7443/banking/callback` is frozen and unrelated.

**Done in S11 once `FRONTDOOR_ID` is set (section 4):** the app reads the client address from `X-Azure-ClientIP` (rate limiting, and the PSU headers sent to the banks). The origin is also reachable without the Front Door,
where anybody can send that header. Setting `Hosting__FrontDoorId` (the id of the shared Front Door profile, not a secret) makes the app trust the header only on requests that carry the same
`X-Azure-FDID`; until the variable is set the header is trusted as sent.

## 5. Database roles and migrations

Neither a laptop nor a GitHub runner can reach the private database, so anything that needs it runs inside the VNet as a Container
Apps Job. Design and reasons: [0004](decisions/0004-migrations-and-database-roles.md).

**`caj-dbinit`** (manual trigger, the `postgres:17-alpine` image pinned by digest, only for `psql`) signs in as the `dbadmin` identity and, idempotently:
creates the app's login role (`pgaadauth_create_principal_with_oid`, non-admin), revokes `CONNECT` from `PUBLIC` and grants it to the app role, and
runs [`infra/dbinit/roles.sql`](../infra/dbinit/roles.sql) in the application database. Scripts: [`dbinit.sh`](../infra/dbinit/dbinit.sh), started by
[`postprovision.sh`](../infra/hooks/postprovision.sh) through [`run-job.sh`](../infra/hooks/run-job.sh).

**Roles and grants.**

| Role | Members | Rights |
|---|---|---|
| `mottainai_owner` (NOLOGIN group) | the `dbadmin` identity | owns every table and `__EFMigrationsHistory`; `CREATE` on schema `public` (revoked from `PUBLIC`). The migrate step does `SET ROLE mottainai_owner` on every connection |
| `mottainai_app` (NOLOGIN group) | the app identity `id-mottainai-web-<env>` | `SELECT/INSERT/UPDATE/DELETE` on tables the owner creates (default privileges), `USAGE` on sequences. After every migration (`AppRoleGrants`): no access to `__EFMigrationsHistory`, `SELECT` only on `mcc_map`, `INSERT`/`SELECT` only on `audit_log` (the INV-1 market tables keep the default data rights, ADR 0017). No DDL; cannot assume the owner role |

**`caj-migrate`** (manual trigger, 0.5 vCPU / 1 GiB, 10 minutes) runs `dotnet Mottainai.Web.dll migrate` with **the application image**, which the
pipeline sets just before starting it. It carries two identities and no new Azure role: `dbadmin` for PostgreSQL (`AZURE_CLIENT_ID`) and the app
identity to pull the image (already `AcrPull`). The `migrate` verb applies the EF Core migrations, runs `AppRoleGrants` and applies the MCC seed; each
step is idempotent, so a failed or repeated run is safe. It never runs at application start-up.

**Pipeline** (`deploy.yml`, on a release or a manual run): `azd provision` → `azd publish web --to <registry>/mottainai-web:<sha>` → `run-job.sh caj-migrate <image>` →
`azd deploy web --from-package <image>` → smoke test. The same image is migrated and deployed. Because migrations run **before** the new revision
while the old one still serves, each one must work for both (expand, then contract).

**The `ltree` extension (S8).** The owner role has no `CREATE` on the database, so `caj-dbinit` creates the extension as the administrator (`CREATE EXTENSION IF NOT EXISTS ltree` in
`roles.sql`), and `infra/modules/postgres.bicep` allow-lists it (`azure.extensions = LTREE`, a dynamic setting that needs no restart). The pipeline already provisions, runs `caj-dbinit` and only then
`caj-migrate`, so the migration finds it in place. The S8 migration is expand-only (the S7 revision keeps working: a trigger fills the new `path` of a category the old code inserts);
the trigger is dropped by a later migration. `migrate` also installs the default classification rules for every existing family, in the explicit system scope. **First run in Azure** (what tests
cannot prove): `caj-dbinit` succeeds, `SELECT extname FROM pg_extension` lists `ltree` (from a one-off job), `caj-migrate` ends `Succeeded`.

**Manual steps and caveats**

- The IBAN key (section 3, step 3), once. **Done for `prod` on 2026-12-12.**
- Deploying from a laptop with a plain `azd up` skips the migrations. After `azd publish`, run them yourself:
  `AZURE_RESOURCE_GROUP=<group> sh infra/hooks/run-job.sh caj-migrate <image>` and then `azd deploy web --from-package <image>`.
- **Checklist for the first run with S3** (what tests cannot prove from a laptop): `caj-dbinit` succeeds with the new `roles.sql` (the Entra administrator
  must be allowed to `CREATE ROLE`, `GRANT` and `ALTER DEFAULT PRIVILEGES FOR ROLE`); `caj-migrate` ends `Succeeded`
  (`az containerapp job execution list -g <rg> -n caj-migrate`); `GET /api/health` stays healthy; and the app identity cannot create tables.
  If `azd deploy --from-package` rejects a registry reference on the azd version CI installs, build and push with `az acr login` + `docker push`
  and update `ca-web` with `az containerapp update --image`.
- Database roles are cluster-wide objects: `azd down` removes the server and the roles with it.

There is deliberately no way to open a SQL session from outside. To inspect data, add a one-off job; do not open the database to the internet.

## 6. Key Vault

RBAC mode, soft delete (90 days) and **purge protection**. Network rule: public network access *Enabled* with default
action **Deny** and a single virtual network rule for `snet-aca` (service endpoint), so the vault answers nobody else.

Trade-off (chosen to save about 8 USD/month, [section 9](#9-estimated-monthly-cost)):

- The public name still resolves; with a **private endpoint** it would not. Moving to one later needs no app change.
- *Disabled* would also block the service endpoint, so it is not an option without a private endpoint.
- The vault holds one key, `dataprotection` (RSA 2048, wrap/unwrap only, created once by hand with `infra/keyvault/create-dataprotection-key.sh`: ARM creates keys through the data plane, which the network rules deny, so Bicep cannot; the script gives you an IP rule and the Crypto Officer role on the vault for a few minutes and takes both back, also on failure): it wraps the
  ASP.NET Data Protection keys that the app stores in PostgreSQL (`data_protection_keys`), which protect the session cookie and the OIDC state. Without
  `KeyVault:Uri` (local) those keys are stored unwrapped in the development database.
- Secrets: `Iban--HmacKey` (S3), the sign-in settings `Auth--*` (S4, section 12) and the market-data keys `Market--*` (INV-1, section 12), which the app reads at start-up with its identity
  (`Secrets User`); the configuration provider only loads secrets with the `Iban--`, `Auth--` and `Market--` prefixes.
- Connector keys (S5): the app creates one certificate per connector, named `eb-<connector id>`, with an RSA 2048 key that is **non-exportable** (`Certificates
  Officer` for the create and delete, `Crypto User` to sign). The vault signs, the private key never leaves it, and the app gets back only the public certificate,
  which is uploaded to Enable Banking. The policy has no lifetime action, because an automatic renewal would create a new key version that Enable Banking would reject.
  Names are unique per connector on purpose: purge protection keeps a deleted certificate's name for 90 days. An existing PEM key can be imported
  as non-exportable instead (`ImportPemAsync`), so a connector registered with a local key keeps working without registering a new certificate.
  [0006](decisions/0006-jwt-signing-in-key-vault.md).
- From your machine the **data plane** (secrets, keys) is refused; the control plane (ARM)
  is not affected. When you need it, add a temporary rule with
  `az keyvault network-rule add -n <vault> --ip-address <your-ip>/32` and remove it afterwards.

## 7. Backups

Automatic backups with point-in-time restore for **14 days**, locally redundant (no geo-redundancy, by decision). The
backup storage up to the size of the provisioned storage is free. A restore creates a new server and, because this one is
private, must be given the delegated subnet and the private DNS zone. The S11 session tests and documents a restore.

## 8. Tear down

```bash
azd down --force --purge
```

This deletes the resource group (including the identities and the managed `ME_…` group). Not removed: the Entra group,
the GitHub environment `prod`, and the **soft-deleted Key Vault**, which purge protection keeps for 90 days and which
holds its name. Deploying again into the same resource group name would collide on that name: recover the vault
(`az keyvault recover --name <vault>`) before the new deployment, or use a different `AZURE_ENV_NAME`. After a tear down run
the bootstrap script again (new identities, new federated credential).

## 9. Estimated monthly cost

**These are estimates**, in USD, for Spain Central, 730 hours a month, taken from the public
[Azure Retail Prices API](https://prices.azure.com/api/retail/prices) (the data behind the Azure pricing pages) on
2026-12-11 and from the billing pages of [Container Apps](https://learn.microsoft.com/azure/container-apps/billing) and its
[virtual network](https://learn.microsoft.com/azure/container-apps/custom-virtual-networks#managed-resources). Check **Cost
analysis** after the first week; the `ME_…` group is the part most worth looking at.

| Resource | List price used | ≈ USD / month |
|---|---|---|
| PostgreSQL B1ms compute | 0.0199 / hour | 14.5 |
| PostgreSQL storage, 32 GiB | 0.1369 / GB-month. Backups within the free allowance (provisioned storage) | 4.4 |
| `ca-web`, always on, 0.5 vCPU + 1 GiB, mostly idle | idle 0.000004 / vCPU-s and / GiB-s, minus the free grant (180 000 vCPU-s, 360 000 GiB-s; it is per subscription, so 16 if other apps use it up) | 13.6 |
| Container Apps environment in your own VNet: 2 standard static public IPs (ingress, egress) | 0.005 / hour each | 7.3 |
| …and 1 standard load balancer | 0.025 / hour (first 5 rules) | 18.3 |
| Container Registry Basic | 0.1666 / day | 5.1 |
| Private DNS zone | 0.50 / zone | 0.5 |
| Log Analytics + Application Insights | 5 GB / month free; capped at 1 GB / day | 0–3 |
| Key Vault, VNet, identities, managed certificate, budget, `caj-dbinit` | negligible | < 1 |
| Shared Front Door (Standard): base fee is already paid by the profile; this site adds only per-GB and per-request traffic | | ≈ 0–1 |
| **Total** | | **≈ 64–69** |
| *Optional:* Key Vault private endpoint + DNS zone | | *+ 8* |

Why it is not lower: the virtual network that keeps PostgreSQL private makes the Container Apps environment carry a load
balancer and two static IPs (about 25 USD, a third of the bill). The compute meters count only because `ca-web` is always
on for the scheduler. Smaller `ca-web` (0.25 vCPU / 0.5 GiB) would save about 6 USD; the budget amount is a parameter
(`BUDGET_AMOUNT`) and should sit above the estimate.

## 10. Manual steps (everything that is not automated)

1. Run the bootstrap (section 3, step 1). Needs Owner on the subscription, and Entra rights to create a group unless you use `POSTGRES_ADMIN_TYPE=User`; once.
2. Set the values in your shell / azd environment / GitHub environment (owner, alert e-mail, budget, database administrator).
3. The Front Door attachment and its DNS records, and the `PUBLIC_HOSTNAME` variable (section 4). Needs rights on the shared profile and zone.
4. Enable Banking redirect URL for the domain (S6).
5. Protect `main` on GitHub (required PR, status checks), which is not something Bicep can do. Also allow Actions to create pull requests (Releasing, in section 3), which Release Please needs.
6. Create the IBAN hashing key in Key Vault, once, before the first S3 deployment (section 3, step 3). Needs a control-plane role on the vault.
7. S4: create the `dataprotection` key, register the Microsoft and/or Google applications, set the `Auth--` secrets and `PUBLIC_HOSTNAME` in the azd environment (section 12).
8. S5: **re-run `infra/bootstrap/bootstrap.sh` before the deployment that adds the `Certificates Officer` assignment**. It widens the condition of the CI identity's
   role-assignment rights by one role; without it the deployment of `keyvault.bicep` is refused. Needs Owner on the subscription, like the first run; it changes nothing else.

## 11. Evidence checklist

```bash
# PostgreSQL is private, Entra only, 14-day PITR
az postgres flexible-server show -g rg-mottainai-prod -n <server> \
  --query "{public:network.publicNetworkAccess, subnet:network.delegatedSubnetResourceId, dns:network.privateDnsZoneArmResourceId, passwordAuth:authConfig.passwordAuth, backupDays:backup.backupRetentionDays, geo:backup.geoRedundantBackup}"
az postgres flexible-server firewall-rule list -g rg-mottainai-prod -n <server>   # refused: private access
az postgres flexible-server ad-admin list -g rg-mottainai-prod -s <server> -o table  # the owner (group or user) and the dbadmin identity only
dig +short <server>.postgres.database.azure.com                                  # no public address from outside the VNet
nc -vz -w 5 <server>.postgres.database.azure.com 5432                            # times out from your machine

# No secrets in the container, no admin user on the registry, tags everywhere
az containerapp show -g rg-mottainai-prod -n ca-web --query "properties.configuration.secrets"   # [] or null
az acr show -n <registry> --query adminUserEnabled                                               # false
az containerapp job execution list -g rg-mottainai-prod -n caj-migrate -o table                  # the latest migration run: Succeeded
az resource list -g rg-mottainai-prod --query "[?tags.app==null].name"                           # []

# HTTPS only
curl -sI http://<host>   | head -1        # 301/302/308 to https
curl -sI https://<host>/ | grep -i strict # strict-transport-security
curl -s  https://<host>/api/health
```

## 12. Sign-in providers (S4)

Sign-in is only through Google and Microsoft ([0005](decisions/0005-external-identity-providers.md)). The app is a confidential OIDC client (code + PKCE);
the registrations and secrets below are created by a person, and none of the values goes into the repository, the workflows or the container environment.

**Microsoft (Entra app registration, in any tenant you control):**

- Supported account types: *Any Entra directory + personal Microsoft accounts* (`AzureADandPersonalMicrosoftAccount`). The app uses the `/common` authority.
- Platform **Web**, redirect URI `https://<PUBLIC_HOSTNAME>/auth/callback/microsoft`. No front-channel logout URL; implicit grant (ID and access tokens) off.
- API permissions: Microsoft Graph delegated `openid`, `profile`, `email` only (remove `User.Read`: the app never calls Graph). No admin consent.
- Credential: a **client secret** (note its expiry date and rotate before it: `infra/keyvault/set-secret.sh Auth--Microsoft--ClientSecret`, then restart).
  A federated credential on `id-mottainai-web-prod` (audience `api://AzureADTokenExchange`, switch `Auth:Microsoft:UseManagedIdentity=true`) is supported but
  **unverified for personal-account users on `/common`**; keep the secret as rollback.

**Google (Google Auth Platform):**

- Audience *External*, publishing status *In production*, scopes `openid`, `email`, `profile` only (non-sensitive: no verification).
- OAuth client of type *Web application*, no JavaScript origins, redirect URI `https://<PUBLIC_HOSTNAME>/auth/callback/google`.

**Providers are optional, one at a time.** A provider whose `ClientId` secret is missing is not registered, and `GET /auth/providers` (public, no secret in
it) tells the SPA which ones exist, so the login, invitation and account pages show only those. Google alone is a valid setup; add the two `Auth--Microsoft--*`
secrets and restart to enable Microsoft. Anyone who already signs in with a provider you later remove cannot use it until it is configured again.

**Data Protection key (once, before the first S4 deployment):**

```bash
KEY_VAULT_NAME=$(azd env get-value KEY_VAULT_NAME) AZURE_RESOURCE_GROUP=$(azd env get-value AZURE_RESOURCE_GROUP) infra/keyvault/create-dataprotection-key.sh
```

It needs Owner or User Access Administrator on the vault, and does nothing when the key exists. **Done for `prod` on 2026-12-12.** Never create a second version: the stored Data Protection key ring could not be unwrapped any more.

**Key Vault secrets** (the vault's data plane is closed, so the script writes them through ARM; the value is typed at a hidden prompt, never an argument):

```bash
export KEY_VAULT_NAME=$(azd env get-value KEY_VAULT_NAME) AZURE_RESOURCE_GROUP=$(azd env get-value AZURE_RESOURCE_GROUP)
for n in Auth--Google--ClientId Auth--Google--ClientSecret Auth--Microsoft--ClientId Auth--Microsoft--ClientSecret Auth--PlatformAdminEmails--0; do
  infra/keyvault/set-secret.sh "$n"
done
```

`Auth--PlatformAdminEmails--0` is the address nominated as **platform administrator** (`--1` for a second). It is not in `appsettings.json` because the
repository is public. The first sign-in whose e-mail matches (and that the provider vouches for: Google `email_verified`, Microsoft only personal accounts)
becomes the administrator while none exists; from then on the identity key counts, not the e-mail. The administrator creates the family at `/admin`.

**Market-data keys (INV-1, optional):** the market explorer reads prices from public sources. Yahoo, the ECB, Wikipedia, Xetra and Börse Frankfurt need no key; Finnhub (company
profiles) and Financial Modeling Prep (fallback) and OpenFIGI (a higher rate) do. A source without a key is reported "not configured" and nothing fails at start-up.

```bash
for n in Market--Finnhub--ApiKey Market--Fmp--ApiKey Market--OpenFigi--ApiKey; do   # only the ones you have
  infra/keyvault/set-secret.sh "$n"
done
```

**SEC contact (INV-5, optional):** the SEC asks every automated client to identify itself with a contact. Set `Market--Sec--UserAgent` to a string that carries a project mailbox (for example `Mottainai/1.0 (project-mailbox@example.org)`; never a person's address, never in the repository). Without it the nightly `Sec` run does nothing and an administrator's run ends `not-configured`. The value is never logged or printed.

```bash
infra/keyvault/set-secret.sh Market--Sec--UserAgent
```

The bulk file of the SEC (`companyfacts.zip`, over a gigabyte) is **read in ranges over HTTPS, one company at a time, and never written to disk** (`HttpRangeStream`): `ca-web` has about 2 GiB of ephemeral storage and 1 GiB of memory, and neither is the constraint. If the SEC stopped honouring `Range`, the file is downloaded only after a free-space check and deleted afterwards (the run reports `insufficient-disk` instead of filling the volume). No new job, no new role and no new secret beyond the one above.

Restart the app after setting one. **Outbound traffic:** `ca-web` calls `query1.finance.yahoo.com`, `fc.yahoo.com`, `finnhub.io`, `financialmodelingprep.com`, `www.wikidata.org`,
`*.wikipedia.org`, `www.ecb.europa.eu`, `api.openfigi.com`, `www.xetra.com`, and (INV-5) `www.sec.gov`, `data.sec.gov`, `filings.xbrl.org` and `query.wikidata.org` (the last two need no key and no new secret); the SPA loads company logos from the hosts the profile names (`img-src https:` in the CSP).
Nothing personal goes to them. Yahoo's terms allow personal use only: keep `Market:AllowPersonalUseSources` on only while the app is a private family one ([market-data.md](market-data.md)).

**Deployment settings:** `PUBLIC_HOSTNAME` in the azd environment (`azd env set PUBLIC_HOSTNAME <host>`; the GitHub variable of the same name feeds the
pipeline) becomes `Auth__PublicOrigin`. The pipeline smoke test checks that `/auth/me` and `/api/members` answer `401` with `application/problem+json` and no
redirect.

**Rate limiting** keys on `X-Azure-ClientIP` (set by the Front Door) and falls back to the remote address; since the origin is also reachable directly, the
limit can be sidestepped by sending that header to the `ca-web` address unless `Hosting__FrontDoorId` is set (S11, section 4), which makes the app trust it only with our Front Door's `X-Azure-FDID`. The windows are in memory per replica, so with two replicas the effective limit is up to double. The API buckets (`RateLimits:*`, defaults in `RateLimitOptions`) are: unsafe `/api` writes 120/min, bank and connector operations 10/min, bulk changes (apply, undo, reclassify, rule apply, merge) 20/min, consent 30/min and the session check 600/min. `/api/health` is not rate limited: the probes share an address with anyone reaching the origin directly, so a limit could make a replica unready. Its result is cached for 5 seconds instead, so a flood costs one database check per window.

**Evidence (S4, after the first sign-in):** DevTools, *Network*: no response contains an `id_token`, `access_token` or JWT; *Application*: only the
`__Host-mottainai` cookie (HttpOnly, Secure, SameSite=Lax, path `/`), empty local and session storage and no `/api` or `/auth` entry in the service worker
caches. The same is checked automatically by `e2e/tests/auth.spec.ts`.

## 13. MCP authorisation certificates (S9)

The MCP authorisation server ([0014](decisions/0014-mcp-audience-isolation.md)) signs and encrypts its tokens with two Key Vault certificates, `oauth-signing` and `oauth-encryption`.
The app **refuses to start in production without them** (the OpenIddict server runs on every request, so a lazy failure would also break sign-in and banking). So:

1. **Before the first deployment that contains S9**, a person runs, once:
   ```bash
   KEY_VAULT_NAME=$(azd env get-value KEY_VAULT_NAME) AZURE_RESOURCE_GROUP=$(azd env get-value AZURE_RESOURCE_GROUP) infra/keyvault/create-oauth-certificates.sh
   ```
   It creates two self-signed RSA 2048 certificates with **exportable** keys (the one deliberate exception to "keys never leave Key Vault": OpenIddict signs and decrypts in process). Like
   `create-dataprotection-key.sh`, it gives you for a few minutes an IP rule and the `Key Vault Certificates Officer` role on the vault and takes both back on exit. It never touches an existing certificate.
2. **No new Azure role.** The app reads them with `Secrets User` (downloads the key) and `Certificates Officer` (lists versions), which it already has.
3. **Rotation** (yearly, or if a key may have leaked): `ROTATE=1 infra/keyvault/create-oauth-certificates.sh` adds a **new version** of each. Restart the revision:
   the newest version signs and encrypts, every enabled unexpired version still validates and decrypts. Keep the old version enabled for **at least 14 days** (the refresh-token lifetime), then disable it;
   people whose connection used it would otherwise have to connect again. **Never disable the only enabled version**: production fails fast without an enabled certificate, so `ca-web` would not start and sign-in
   and banking would go down with it. A key that may have leaked is replaced the same way (`ROTATE=1`, restart, then disable the old version at once), which ends every connection that depended on it.
4. **Outbound HTTPS to `claude.ai`**: Claude identifies itself with a metadata document that the app fetches (public addresses only, no redirects, 5 s, 64 KB). Container Apps egress is open by default;
   if you restrict it, allow `claude.ai` (and `claude.com`).
5. **Front Door**: the route for `/*` of section 4 already carries `/mcp`, `/oauth/*` and `/.well-known/*`. Keep it uncached. The shared WAF policy must not block `POST /mcp` (JSON-RPC bodies),
   `POST /oauth/token` or `POST /oauth/register`, and, as for the other redirects, must not log or match the query string of `/oauth/authorize`. Streamable HTTP answers JSON or a short event
   stream: do not add response buffering rules that hold it.
6. `Auth:PublicOrigin` must be the public URL: it is the issuer and the audience (`https://<host>/mcp`) of every token.
7. **Kill switch**: `Mcp__Enabled=false` on `ca-web` (then restart) makes `/mcp`, `/oauth/register`, the consent API and the discovery documents answer 404, refuses authorisation and stops refresh.
   Disconnecting one connection is Account → Connected apps; ending all of them is rotating the certificates and disabling the old version (point 3), never disabling the only one.

**Evidence (S9, after the first real connection):** in Claude, *Settings → Connectors*: the connector shows *Connected*; in the app, Account → Connected apps lists it; ask Claude to read the
Housekeeping tree and to propose a reclassification, check the diff before applying; disconnect it and check that Claude's next call fails. In the audit log: `mcp.consent.granted`,
`mcp.tool.called` (tool and outcome only) and `mcp.connection.revoked`.

## State of the first deployment

Provisioned and deployed from a developer machine on 2026-12-11 with `azd provision` and `azd deploy`; everything below was
checked against the live resources.

| Check | Result |
|---|---|
| `GET /api/health` on the default `*.azurecontainerapps.io` name | `200`, `Healthy`, with the `PostgreSql` check healthy: the app connects with a managed-identity token, no password |
| `GET /` | the SPA (`<div id="root">`) |
| HTTPS | HTTP answers `301` to HTTPS; `strict-transport-security: max-age=31536000` |
| Dev-only routes in production | `/health` and `/alive` answer `404` (as checked in S2; since S6 `/banking/callback` is the real redirect and `/dev/*` no longer exists) |
| PostgreSQL | `publicNetworkAccess: Disabled`, delegated subnet, private DNS zone, `passwordAuth: Disabled`, B1ms v17, 14 backup days, no geo-redundancy |
| Firewall rules | the API refuses: "not supported for a server without public access enabled" |
| From a developer machine | the server name resolves only to the private zone ("Name has no usable address"), so a connection with a valid Entra token fails before reaching the network |
| Entra administrators | the owner's user and `id-mottainai-dbadmin-prod`; the app identity is not one |
| `caj-dbinit` | created the app's role (`Created role for "id-mottainai-web-prod"`), revoked `CONNECT` from `PUBLIC` and granted it to the app role |
| `ca-web` secrets block | empty; environment holds the database host, role name, client id and Application Insights connection string |
| Registry | Basic, admin user off, anonymous pull off |
| Key Vault from a developer machine | `Forbidden: Client address is not authorized ... bypass is set to None`; default action Deny, one virtual network rule, RBAC, soft delete, purge protection |
| App identity roles | `AcrPull` (registry), `Crypto User` and `Secrets User` (vault), `Metrics Publisher` (Application Insights): four, each on one resource |
| Tags | `app`, `env`, `owner` on every resource |
| Budget | `budget-mottainai-prod`, monthly 80, alerts at 80 % actual and 100 % forecast |
| Public hostname (through the shared Front Door) | `/api/health` `200` `Healthy` with PostgreSQL; the SPA; a valid managed certificate (DigiCert, 6 months); HSTS passes through; HTTP answers `307` to HTTPS; `x-cache: CONFIG_NOCACHE` on `/api`; `/dev/*` and `/banking/callback` answer `404` |

### What differed from the design

- **The PostgreSQL administrator is a user, not a group.** The tenant does not let the owner create Entra groups, so the
  bootstrap ran with `POSTGRES_ADMIN_TYPE=User`. Switching to a group later is a change of three values.
- **Cost:** the estimate rose from about 30–40 to about 64–69 USD/month (section 9): the VNet-injected Container Apps
  environment carries a load balancer and two static IPs. The budget was set to 80.
- **`ca-web` is created with a placeholder image and without probes**, because no image exists before the first deploy; the
  probes appear on the next provision, which reads the deployed image through `fetch-container-image.bicep`. The first
  version read it from the same module and ARM reported a circular dependency; this was found and fixed on the second
  provision.
- **The domain goes through the organisation's shared Front Door, not directly to Container Apps.** The owner offered that
  profile; the Container Apps managed-certificate route was designed first and is still supported (section 4). Front Door
  needed about 15 minutes to issue the certificate and roll the configuration out to its edge nodes; until then the edge served
  its default certificate. The CLI flags for `az afd route`, `security-policy` and TXT records differ from what one would
  guess, which `infra/frontdoor/add-site.sh` now encodes.
- **Application Insights' Failure Anomalies rule** is created by Azure itself, untagged and tied to an action group in
  another resource group; it is declared in Bicep so that it carries the tags and depends on nothing outside the group.
- **Known, not S2:** the S1b spike registers ASP.NET data protection, which logs that its keys are not persisted. Nothing
  uses them in Azure yet and the spike code goes away in S6; S4 (cookies) must give data protection a persistent key store.
