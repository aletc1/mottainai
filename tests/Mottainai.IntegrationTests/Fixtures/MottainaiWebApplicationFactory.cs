using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration.Json;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>Starts the real Web application in the given environment against the given PostgreSQL connection string.</summary>
public sealed class MottainaiWebApplicationFactory(
    string environment,
    string connectionString,
    string? applicationInsightsConnectionString = null,
    string? ibanHmacKey = null,
    IReadOnlyDictionary<string, string?>? settings = null,
    ILoggerProvider? loggerProvider = null,
    Action<IServiceCollection>? configureServices = null)
    : WebApplicationFactory<Program>
{
    /// <summary>A connection string nobody listens on, for tests that must not depend on a database.</summary>
    public const string UnreachableConnectionString =
        "Host=127.0.0.1;Port=1;Username=test;Password=unit-test-password;Database=test;Timeout=2;Command Timeout=2";

    public static readonly string TestIbanHmacKey = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 7)).ToArray());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);

        // Development loads the developer's user-secrets (real Enable Banking apps). Tests must not depend on, or call out
        // with, whatever happens to be configured on one machine.
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var secrets = configuration.Sources.OfType<JsonConfigurationSource>().Where(s => s.Path?.EndsWith("secrets.json", StringComparison.Ordinal) == true).ToList();
            foreach (var source in secrets)
            {
                configuration.Sources.Remove(source);
            }
        });

        // UseSetting lands in host configuration early enough for the Aspire Npgsql client integration to see it.
        builder.UseSetting("ConnectionStrings:mottainaidb", connectionString);

        // The IBAN key is required at start-up. A throwaway value that only exists in tests (32 bytes, base64).
        builder.UseSetting("Iban:HmacKey", ibanHmacKey ?? TestIbanHmacKey);

        // The import worker is off unless a test asks for it: tests drive the processor by hand, so what ran and when is not a matter of timing.
        builder.UseSetting("Import:WorkerEnabled", "false");
        builder.UseSetting("Sync:Enabled", "false");
        builder.UseSetting("Market:SchedulerEnabled", "false");
        builder.UseSetting("Market:WorkerEnabled", "false");

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        // The OpenIddict server needs signing and encryption keys; a deployed instance reads them from Key Vault and refuses to start without them. Tests get
        // throwaway ones, like the IBAN key.
        builder.ConfigureServices(services => Mottainai.Web.Infrastructure.OAuth.OAuthServerExtensions.AddEphemeralOAuthKeys(services));

        if (configureServices is not null)
        {
            builder.ConfigureServices(configureServices);
        }

        if (loggerProvider is not null)
        {
            builder.ConfigureLogging(logging => logging.AddProvider(loggerProvider));
        }

        if (applicationInsightsConnectionString is not null)
        {
            builder.UseSetting("APPLICATIONINSIGHTS_CONNECTION_STRING", applicationInsightsConnectionString);
        }
    }
}
