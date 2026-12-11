using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Health;

namespace Mottainai.IntegrationTests.Controllers;

[Collection(PostgresCollectionDefinition.Name)]
public class HealthControllerTests(PostgresFixture postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Get_WithDatabaseUp_ReturnsHealthyIncludingPostgres()
    {
        await using var factory = new MottainaiWebApplicationFactory(Environments.Production, postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<HealthStatusDto>(TestContext.Current.CancellationToken);
        body.ShouldNotBeNull();
        body.Status.ShouldBe("Healthy");
        body.Checks.Select(check => check.Name).ShouldBe(["PostgreSql", "self"]);
        body.Checks.ShouldAllBe(check => check.Status == "Healthy");
    }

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
