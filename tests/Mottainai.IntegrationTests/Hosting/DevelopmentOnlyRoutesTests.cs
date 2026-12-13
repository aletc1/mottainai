using System.Net;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Hosting;

/// <summary>What exists only to help development must not exist in Production: a real 404, never the SPA and never a response from the endpoint.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DevelopmentOnlyRoutesTests(PostgresFixture postgres)
{
    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/health")]
    [InlineData("/alive")]
    [InlineData("/openapi/v1.json")]
    [InlineData("/openapi")]
    [InlineData("/dev/anything")]
    [InlineData("/dev/banking/callback")]
    [InlineData("/api/admin/diagnostics/connector-key")]
    public async Task InProduction_TheDevelopmentAndSpikeRoutes_Answer404(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var browser = host.NewBrowser();

        (await browser.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"GET {path}");
        (await browser.PostAsync(path)).StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }
}
