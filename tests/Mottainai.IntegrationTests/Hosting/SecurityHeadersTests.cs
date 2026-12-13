using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Hosting;

/// <summary>The response headers of S11: a strict policy without inline code, CORP everywhere and COOP everywhere except the windows an OAuth client opens.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class SecurityHeadersTests(PostgresFixture postgres)
{
    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/api/health")]
    [InlineData("/auth/providers")]
    [InlineData("/.well-known/oauth-authorization-server")]
    [InlineData("/does-not-exist/at-all.js")]
    public async Task EveryResponse_HasAPolicyWithoutInlineCode_AndTheBaselineHeaders(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync(path);

        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        csp.ShouldContain("script-src 'self';");
        csp.ShouldContain("style-src 'self';");
        csp.ShouldNotContain("'unsafe-inline'");
        csp.ShouldNotContain("'unsafe-eval'");
        csp.ShouldContain("frame-ancestors 'none'");
        csp.ShouldContain("object-src 'none'");
        csp.ShouldContain("base-uri 'none'");
        response.Headers.GetValues("X-Content-Type-Options").Single().ShouldBe("nosniff");
        response.Headers.GetValues("Referrer-Policy").Single().ShouldBe("strict-origin-when-cross-origin");
        response.Headers.GetValues("Permissions-Policy").Single().ShouldBe("camera=(), microphone=(), geolocation=(), payment=()");
        response.Headers.GetValues("Cross-Origin-Resource-Policy").Single().ShouldBe("same-origin");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheApi_IsolatesItsBrowsingContext()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync("/api/health");

        response.Headers.GetValues("Cross-Origin-Opener-Policy").Single().ShouldBe("same-origin");
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/auth/providers")]
    [InlineData("/oauth/authorize")]
    [InlineData("/consent")]
    [InlineData("/login")]
    public async Task TheSignInAndConsentChain_KeepsTheOpener(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync(path);

        response.Headers.Contains("Cross-Origin-Opener-Policy").ShouldBeFalse($"{path} is opened by a client that must keep window.opener");
        response.Headers.GetValues("Cross-Origin-Resource-Policy").Single().ShouldBe("same-origin");
    }
}
