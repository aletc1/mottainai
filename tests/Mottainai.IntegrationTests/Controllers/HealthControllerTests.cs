using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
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
    [Trait("Category", "Integration")]
    public async Task Get_AnsweredFromTheCache_WithinAFewSeconds_RunsTheChecksOnce()
    {
        var runs = 0;
        await using var factory = new MottainaiWebApplicationFactory(
            Environments.Production, postgres.ConnectionString,
            configureServices: services => services.AddHealthChecks().AddCheck("counter", () =>
            {
                Interlocked.Increment(ref runs);
                return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy();
            }));
        using var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            (await client.GetAsync("/api/health", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        runs.ShouldBe(1);
    }
}
