using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>Starts the real Web application in the given environment against the given PostgreSQL connection string.</summary>
public sealed class MottainaiWebApplicationFactory(string environment, string connectionString)
    : WebApplicationFactory<Program>
{
    /// <summary>A connection string nobody listens on, for tests that must not depend on a database.</summary>
    public const string UnreachableConnectionString =
        "Host=127.0.0.1;Port=1;Username=test;Password=unit-test-password;Database=test;Timeout=2;Command Timeout=2";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);

        // UseSetting lands in host configuration early enough for the Aspire Npgsql client integration to see it.
        builder.UseSetting("ConnectionStrings:mottainaidb", connectionString);
    }
}
