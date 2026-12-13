using System.Net;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>The S9 transport rules that hold before any OAuth endpoint exists: no bearer on the REST API, the baseline headers, and server prefixes that never fall back to the SPA.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ProtocolSecurityTests(PostgresFixture postgres)
{
    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/api/members")]
    [InlineData("/api/health")]
    [InlineData("/auth/me")]
    public async Task ABearerTokenOnTheRestApiOrAuth_IsRefused_EvenWithAValidSession(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer not-a-real-token");

        var response = await browser.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("bearer-not-accepted");
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryResponse_CarriesTheBaselineSecurityHeaders()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync("/api/health");

        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        csp.ShouldContain("frame-ancestors 'none'");
        csp.ShouldContain("script-src 'self'");
        csp.ShouldNotContain("script-src 'self' 'unsafe-inline'");
        csp.ShouldContain("img-src 'self' data: https:", Case.Sensitive, "the bank picker shows each bank's logo from the provider's host");
        response.Headers.GetValues("X-Content-Type-Options").Single().ShouldBe("nosniff");
        response.Headers.Contains("Referrer-Policy").ShouldBeTrue();
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/oauth/does-not-exist")]
    [InlineData("/.well-known/does-not-exist")]
    public async Task AnUnknownProtocolPath_StaysA404_NeverTheSpa(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldNotBe("text/html");
    }
}
