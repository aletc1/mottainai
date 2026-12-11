using System.Net;
using Microsoft.Extensions.Hosting;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Controllers;

/// <summary>These tests never touch the database or Enable Banking, so they need neither a container nor network.</summary>
public class BankingCallbackControllerTests
{
    [Fact]
    public async Task Get_InDevelopment_WithAnInvalidState_Returns400WithoutShowingTheCode()
    {
        await using var factory = CreateFactory(Environments.Development);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/banking/callback?code=secret-code&state=forged", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        response.Headers.CacheControl?.NoStore.ShouldBeTrue();
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("Invalid, expired or already used state");
        html.ShouldNotContain("secret-code");
        html.ShouldNotContain("forged");
    }

    [Fact]
    public async Task Get_InDevelopment_EncodesTheBankError()
    {
        await using var factory = CreateFactory(Environments.Development);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/banking/callback?error=%3Cscript%3Ealert(1)%3C/script%3E", TestContext.Current.CancellationToken);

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
    [InlineData("/dev/eb/apps")]
    [InlineData("/dev/eb/aspsps?app=x")]
    [InlineData("/dev/eb/connect?app=x&aspsp=y")]
    [InlineData("/dev/eb/sessions")]
    [InlineData("/dev/eb/dump?session=x")]
    public async Task DevEndpoints_OutsideDevelopment_Return404(string path)
    {
        await using var factory = CreateFactory(Environments.Production);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DevApps_InDevelopmentWithoutConfiguredApps_ReturnsAnEmptyList()
    {
        await using var factory = CreateFactory(Environments.Development);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/dev/eb/apps", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("[]");
    }

    [Fact]
    public async Task DevConnect_WithAnUnknownApp_Returns404()
    {
        await using var factory = CreateFactory(Environments.Development);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/dev/eb/connect?app=nope&aspsp=x", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/does-not-exist")]
    [InlineData("/banking/other")]
    [InlineData("/dev/other")]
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
