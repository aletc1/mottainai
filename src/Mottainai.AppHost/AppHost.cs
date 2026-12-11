using System.Globalization;


// Local-development orchestrator (`aspire run` or `dotnet run --project src/Mottainai.AppHost`).
// It starts PostgreSQL in a container, the Web project and the Vite dev server, with health-ordered start and one
// dashboard for logs, traces and metrics. Azure deployments do not use it; infra/ is the source of truth there (S2).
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

// ── Web (API + SPA host) ───────────────────────────────────────────────────────────────────────────────────────
// Launch profile "https" pins https://localhost:7443 (see Mottainai.Web/Properties/launchSettings.json).
var web = builder.AddDotnetProject("web", "../Mottainai.Web/Mottainai.Web.csproj", options => options.LaunchProfileName = "https")
    .WithReference(database)
    .WaitFor(database)
    // /api/health exists in every environment (/health only in Development), so the probe cannot 404 if the environment changes.
    .WithHttpHealthCheck("/api/health")
    .WithExternalHttpEndpoints();

// ── Frontend (Vite dev server) ─────────────────────────────────────────────────────────────────────────────────
// In development Vite serves the SPA with hot reload on 5273 and proxies /api and /banking to the Web project
// (web/vite.config.ts reads the address Aspire injects through WithReference).
// Aspire runs Vite on a dynamic port behind its own endpoint; the endpoint's host port is pinned so the URL is stable.
var frontend = builder.AddViteApp("frontend", "../../web")
    .WithEndpoint("http", endpoint => endpoint.Port = 5273)
    .WithReference(web)
    .WaitFor(web);

// When publishing, the built SPA is copied into the Web project's wwwroot so one container serves both (same origin).
web.PublishWithContainerFiles(frontend, "wwwroot");

builder.Build().Run();
