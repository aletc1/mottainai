using Azure.Identity;
using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// Common Aspire services: service discovery, resilience, health checks and OpenTelemetry.
/// Referenced by every service project of the solution.
/// </summary>
public static class Extensions
{
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";
    private const string BankingCallbackPath = "/banking/callback";

    // The OIDC callbacks carry a one-time authorisation code and the state in the query string, like the bank redirect.
    private const string AuthCallbackPath = "/auth/callback";

    // S9: the authorisation request of an MCP client holds its state and PKCE challenge, and the consent screen's API takes that whole request as one query value.
    private static readonly string[] OAuthPaths = ["/oauth", "/api/oauth/consent"];
    private const string ApplicationInsightsConnectionStringKey = "APPLICATIONINSIGHTS_CONNECTION_STRING";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();

        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // Resilience (retry, circuit breaker, timeouts) on every outgoing HttpClient by default.
            http.AddStandardResilienceHandler();

            http.AddServiceDiscovery();
        });

        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter("Mottainai.Sync")
                    .AddMeter("Mottainai.Market");
            })
            .WithTracing(tracing =>
            {
                tracing.AddSource(builder.Environment.ApplicationName)
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        // Health probes would otherwise drown the traces.
                        options.Filter = context =>
                            !context.Request.Path.StartsWithSegments(HealthEndpointPath)
                            && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath);

                        // The bank redirect carries a one-time authorisation code and the state in its query string,
                        // which the instrumentation would otherwise record verbatim as url.query.
                        options.EnrichWithHttpRequest = (activity, request) =>
                        {
                            if (request.Path.StartsWithSegments(BankingCallbackPath) || request.Path.StartsWithSegments(AuthCallbackPath)
                                || OAuthPaths.Any(path => request.Path.StartsWithSegments(path)))
                            {
                                activity.SetTag("url.query", "[redacted]");
                            }
                        };
                    })
                    // Outgoing calls carry the market symbols, the Crumb and, for FMP, the API key in the query string, and
                    // the bank client's URLs may too: no span keeps a query or a full URL.
                    .AddHttpClientInstrumentation(options =>
                        options.EnrichWithHttpRequestMessage = (activity, request) =>
                        {
                            activity.SetTag("url.query", "[redacted]");
                            if (request.RequestUri is { IsAbsoluteUri: true } uri)
                            {
                                activity.SetTag("url.full", uri.GetLeftPart(UriPartial.Path));
                            }
                        });
            });

        builder.AddOpenTelemetryExporters();

        return builder;
    }

    private static TBuilder AddOpenTelemetryExporters<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        if (useOtlpExporter)
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }

        // Application Insights (Azure only): the exporter, not the Azure Monitor distro, so the instrumentation above
        // (health-probe filter, /banking/callback query redaction) stays the only one. The resource has local
        // authentication disabled, so telemetry is accepted only with a Microsoft Entra token: the managed identity
        // named by AZURE_CLIENT_ID. The connection string holds no secret.
        if (!string.IsNullOrWhiteSpace(builder.Configuration[ApplicationInsightsConnectionStringKey]))
        {
            builder.Services.AddOpenTelemetry().UseAzureMonitorExporter(options =>
            {
                options.ConnectionString = builder.Configuration[ApplicationInsightsConnectionStringKey];
                options.Credential = new DefaultAzureCredential();

                // Nothing is spooled to the container's disk while the ingestion endpoint is unreachable.
                options.DisableOfflineStorage = true;
            });
        }

        return builder;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            // Liveness: the process is responsive.
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    /// <summary>
    /// Maps <c>/health</c> (all checks) and <c>/alive</c> (liveness only) in Development. They are not exposed in other
    /// environments: the public health endpoint is <c>/api/health</c>, which reports statuses only.
    /// </summary>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapHealthChecks(HealthEndpointPath).AllowAnonymous();

            app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
            {
                Predicate = r => r.Tags.Contains("live")
            }).AllowAnonymous();
        }

        return app;
    }
}
