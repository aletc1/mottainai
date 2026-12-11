using System.Net;
using Microsoft.Extensions.Hosting;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Hosting;

/// <summary>No container needed: the database is unreachable on purpose, only the host start-up matters.</summary>
public class ApplicationInsightsTests
{
    // Syntactically valid, points at nothing: the exporter must not stop the app from starting or answering.
    private const string FakeConnectionString = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:1/";

    [Theory]
    [InlineData(null)]
    [InlineData(FakeConnectionString)]
    public async Task Host_StartsAndAnswersHealth_WithOrWithoutApplicationInsights(string? connectionString)
    {
        await using var factory = new MottainaiWebApplicationFactory(
            Environments.Production,
            MottainaiWebApplicationFactory.UnreachableConnectionString,
            applicationInsightsConnectionString: connectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        // The database is down, so 503: what matters is that the host is up and the JSON endpoint answers.
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
