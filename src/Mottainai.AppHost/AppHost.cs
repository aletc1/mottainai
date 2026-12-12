using System.Globalization;


// Local-development orchestrator (`aspire run` or `dotnet run --project src/Mottainai.AppHost`).
// It starts PostgreSQL in a container, the Web project and the Vite dev server, with health-ordered start and one
// dashboard for logs, traces and metrics. Azure deployments do not use it: infra/ (Bicep) and the root Dockerfile are the source of truth there.
//
// Ports are fixed on purpose: https://localhost:7443/banking/callback is registered as a redirect URL in
// Enable Banking, which matches it exactly. Because of that (and the shared database container) only one checkout can
// run the AppHost at a time.
var builder = DistributedApplication.CreateBuilder(args);

// ── Database ───────────────────────────────────────────────────────────────────────────────────────────────────
// The container and its data must outlive the AppHost, branch switches and worktrees, so that local development data
// is never lost:
//  - a fixed container name, so every checkout reuses ONE container instead of creating its own;
//  - an explicitly named volume (not the generated one);
//  - a persistent lifetime, so the container is left running when the AppHost stops;
//  - a fixed throwaway dev password (appsettings.json), because a generated one would stop matching the data
//    directory on the second start;
//  - the image major version pinned, so an Aspire upgrade cannot swap the engine under the existing volume.
// The host port defaults to 5433 (not 5432) to stay clear of any other local PostgreSQL; override with Ports__Postgres.
var postgresPort = int.Parse(builder.Configuration["Ports:Postgres"] ?? "5433", CultureInfo.InvariantCulture);
var postgresPassword = builder.AddParameter("postgres-password", secret: true);

var postgres = builder.AddPostgres("postgres", password: postgresPassword, port: postgresPort)
    .WithImageTag("17")
    .WithContainerName("mottainai-postgres")
    .WithDataVolume("mottainai-pgdata")
    .WithLifetime(ContainerLifetime.Persistent);

// The resource name is also the connection string key read by the Web project (Infrastructure).
var database = postgres.AddDatabase("mottainaidb");

// ── Migrations ─────────────────────────────────────────────────────────────────────────────────────────────────
// The same `migrate` verb that the pipeline runs in Azure (docs/decisions/0004-migrations-and-database-roles.md): it applies the EF Core
// migrations and seeds, then exits. The web project waits for it, so a fresh database is ready before the API starts. Locally the
// PostgreSQL user is a superuser; the owner/app role split exists in Azure and in the integration tests.
var migrate = builder.AddDotnetProject("migrate", "../Mottainai.Web/Mottainai.Web.csproj", options => options.ExcludeLaunchProfile = true)
    .WithArgs("migrate")
    .WithReference(database)
    .WaitFor(database);

// ── Mock sign-in provider ──────────────────────────────────────────────────────────────────────────────────────
// Sign-in is only through Google and Microsoft (docs/decisions/0005). Locally both are played by ONE mock OpenID Connect server with two issuers (/google and
// /microsoft), so nobody needs a client id to run the app. Its login page asks for a subject and the claims the real provider would send, e.g.
// {"email": "dev-admin@mottainai.local", "email_verified": true, "name": "Dev Admin"}. To try the real providers, run the Web project alone with the
// Auth:Google:* and Auth:Microsoft:* values in user-secrets (docs/architecture.md).
const int mockOidcPort = 8090;
const string mockGoogleIssuer = "http://localhost:8090/google";
const string mockMicrosoftIssuer = "http://localhost:8090/microsoft";
var oidc = builder.AddContainer("oidc", "ghcr.io/navikt/mock-oauth2-server", "2.1.10")
    .WithHttpEndpoint(port: mockOidcPort, targetPort: 8080, name: "http")
    .WithEnvironment("JSON_CONFIG", """{"interactiveLogin": true}""");

// ── Web (API + SPA host) ───────────────────────────────────────────────────────────────────────────────────────
// Launch profile "https" pins https://localhost:7443 (see Mottainai.Web/Properties/launchSettings.json).
var web = builder.AddDotnetProject("web", "../Mottainai.Web/Mottainai.Web.csproj", options => options.LaunchProfileName = "https")
    .WithReference(database)
    .WaitForCompletion(migrate)
    // The browser only ever sees the Vite address (it proxies /auth and /api), so that is the origin the redirect_uri and the CSRF check use.
    .WithEnvironment("Auth__PublicOrigin", "http://localhost:5273")
    // The URL registered in Enable Banking, matched exactly: the SPA is on the Vite port, but the bank sends people back to the frozen HTTPS one.
    .WithEnvironment("Banking__CallbackUrl", "https://localhost:7443/banking/callback")
    .WithEnvironment("Auth__AllowInsecureProviders", "true")
    .WithEnvironment("Auth__Google__ClientId", "mottainai-dev")
    .WithEnvironment("Auth__Google__ClientSecret", "dev-only-throwaway")
    .WithEnvironment("Auth__Google__Authority", mockGoogleIssuer)
    .WithEnvironment("Auth__Microsoft__ClientId", "mottainai-dev")
    .WithEnvironment("Auth__Microsoft__ClientSecret", "dev-only-throwaway")
    .WithEnvironment("Auth__Microsoft__Authority", mockMicrosoftIssuer)
    // The first platform administrator; sign in through the mock with this e-mail (verified).
    .WithEnvironment("Auth__PlatformAdminEmails__0", "dev-admin@mottainai.local")
    .WaitFor(oidc)
    // /api/health exists in every environment (/health only in Development), so the probe cannot 404 if the environment changes.
    .WithHttpHealthCheck("/api/health")
    .WithExternalHttpEndpoints();

// ── Frontend (Vite dev server) ─────────────────────────────────────────────────────────────────────────────────
// In development Vite serves the SPA with hot reload on 5273 and proxies /api and /banking to the Web project
// (web/vite.config.ts reads the address Aspire injects through WithReference).
// Aspire runs Vite on a dynamic port behind its own endpoint; the endpoint's host port is pinned so the URL is stable.
builder.AddViteApp("frontend", "../../web")
    .WithEndpoint("http", endpoint => endpoint.Port = 5273)
    .WithReference(web)
    .WaitFor(web);

builder.Build().Run();
