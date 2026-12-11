using System.Net;
using Microsoft.Extensions.Hosting;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Controllers;

/// <summary>These tests never touch the database, so they need no container.</summary>
public class BankingCallbackControllerTests
{
    [Fact]
    public async Task Get_InDevelopment_DisplaysCodeStateAndError()
    {
        await using var factory = CreateFactory(Environments.Development);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/banking/callback?code=x&state=y&error=denied", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        response.Headers.CacheControl?.NoStore.ShouldBeTrue();
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("""<dd id="code">x</dd>""");
        html.ShouldContain("""<dd id="state">y</dd>""");
        html.ShouldContain("""<dd id="error">denied</dd>""");
    }

    [Fact]
    public async Task Get_InDevelopment_EncodesMaliciousValues()
    {
        await using var factory = CreateFactory(Environments.Development);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/banking/callback?code=%3Cscript%3Ealert(1)%3C/script%3E", TestContext.Current.CancellationToken);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldNotContain("<script>alert(1)</script>");
        html.ShouldContain("&lt;script&gt;");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Get_OutsideDevelopment_Returns404(string environment)
    {
        await using var factory = CreateFactory(environment);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/banking/callback?code=x&state=y", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/does-not-exist")]
    [InlineData("/banking/other")]
    [InlineData("/health")]
    [InlineData("/alive")]
    [InlineData("/openapi/v1.json")]
    public async Task Get_UnknownServerRoute_Returns404InsteadOfTheSpa(string path)
    {
        await using var factory = CreateFactory(Environments.Production);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static MottainaiWebApplicationFactory CreateFactory(string environment) =>
        new(environment, MottainaiWebApplicationFactory.UnreachableConnectionString);
}
