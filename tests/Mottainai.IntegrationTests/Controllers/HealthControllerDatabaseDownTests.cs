using System.Net;
using Microsoft.Extensions.Hosting;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Controllers;

/// <summary>Deliberately outside the Postgres collection: it needs no container, so it runs without Docker.</summary>
public class HealthControllerDatabaseDownTests
{
    [Fact]
    public async Task Get_WithDatabaseDown_Returns503WithoutLeakingConnectionDetails()
    {
        await using var factory = new MottainaiWebApplicationFactory(
            Environments.Production,
            MottainaiWebApplicationFactory.UnreachableConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        raw.ShouldContain("Unhealthy");
        raw.ShouldNotContain("unit-test-password");
        raw.ShouldNotContain("127.0.0.1");
    }
}
