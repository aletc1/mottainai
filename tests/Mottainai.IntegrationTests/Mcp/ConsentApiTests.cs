using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>The consent screen's API, and the whole consent round trip through it (no hand-minted ticket): context, approve, authorize, token; deny; and every way it is refused.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ConsentApiTests(PostgresFixture postgres)
{
    private sealed record Setup(AuthTestHost Host, Family Family, TestBrowser Browser, OAuthTestClient Client) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Host.DisposeAsync();

        public string RequestPath(string scope = "finance.read finance.write offline_access", string state = "state-1") => Client.AuthorizeUrl(scope, state: state);

        public static string Context(string request) => "/api/oauth/consent?request=" + Uri.EscapeDataString(request);
    }

    private async Task<Setup> NewSetupAsync()
    {
        var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);
        await OAuthTestClient.RegisterClientAsync(host);
        return new Setup(host, family, browser, new OAuthTestClient(host));
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheContext_SaysWhoIsAsking_WhatForAndWhichFamily_AndIsNeverCached()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.GetAsync(Setup.Context(s.RequestPath()));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = await JsonAsync(response);
        body.GetProperty("unverified").GetBoolean().ShouldBeTrue();
        body.GetProperty("client").GetProperty("name").GetString().ShouldBe("Test client");
        body.GetProperty("client").GetProperty("redirectHost").GetString().ShouldBe("claude.test");
        body.GetProperty("family").GetProperty("name").GetString().ShouldBe("fam");
        body.GetProperty("scopes").EnumerateArray().Select(e => (e.GetProperty("name").GetString(), e.GetProperty("required").GetBoolean()))
            .ShouldBe([("finance.read", true), ("finance.write", false)]);
        body.GetProperty("staysConnected").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheContext_OnlyOffersWhatWasAskedFor()
    {
        await using var s = await NewSetupAsync();

        var body = await JsonAsync(await s.Browser.GetAsync(Setup.Context(s.RequestPath("finance.read"))));

        body.GetProperty("scopes").EnumerateArray().Select(e => e.GetProperty("name").GetString()).ShouldBe(["finance.read"]);
        body.GetProperty("staysConnected").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheContext_NeedsASession()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Host.NewBrowser().GetAsync(Setup.Context(s.RequestPath()));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("https://evil.test/oauth/authorize?client_id=mcp-test-client")]
    [InlineData("//evil.test/oauth/authorize?client_id=x")]
    [InlineData("/api/members")]
    [InlineData("/oauth/authorize")]
    [InlineData("/oauth/authorize?client_id=mcp-test-client")]
    [InlineData("")]
    public async Task ARequestThatIsNotALocalAuthorizeUrl_IsRefused(string request)
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.GetAsync(Setup.Context(request));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("invalid-request");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARequestWithRepeatedParameters_OrAWeakChallengeMethod_IsRefused()
    {
        await using var s = await NewSetupAsync();
        var path = s.RequestPath();

        foreach (var tampered in new[] { path + "&client_id=other", path + "&redirect_uri=https://evil.test/cb", path.Replace("S256", "plain"), path.Replace("response_type=code", "response_type=token"), path + "\r\nX: y" })
        {
            (await s.Browser.GetAsync(Setup.Context(tampered))).StatusCode.ShouldBe(HttpStatusCode.BadRequest, tampered);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnknownClient_OrAnUnregisteredRedirect_IsRefused_BeforeAnythingIsShown()
    {
        await using var s = await NewSetupAsync();

        var unknown = await s.Browser.GetAsync(Setup.Context(s.Client.AuthorizeUrl(clientId: "nobody")));
        var wrongRedirect = await s.Browser.GetAsync(Setup.Context(s.Client.AuthorizeUrl(redirectUri: "https://evil.test/cb")));

        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        wrongRedirect.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await wrongRedirect.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("unknown-client");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ApprovingThroughTheApi_ThenAuthorizing_IssuesACode_AndTheTokenReachesMcp()
    {
        await using var s = await NewSetupAsync();
        var request = s.RequestPath();

        var approve = await s.Browser.PostAsync("/api/oauth/consent/approve", new { request, scopes = new[] { "finance.read", "finance.write" } });

        approve.StatusCode.ShouldBe(HttpStatusCode.OK);
        approve.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await JsonAsync(approve)).GetProperty("redirect").GetString().ShouldBe(request);
        approve.Headers.GetValues("Set-Cookie").Single(c => c.Contains("mottainai-consent", StringComparison.Ordinal)).ToLowerInvariant().ShouldContain("httponly");

        var code = await s.Client.AuthorizeCodeAsync(s.Browser, request);
        var token = await s.Client.ExchangeCodeAsync(code);
        token.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tokens = await OAuthTestClient.ReadTokensAsync(token);
        tokens.Scope!.Split(' ').ShouldBe(["finance.read", "finance.write", "offline_access"], ignoreOrder: true);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UntickingWrite_GrantsReadOnly()
    {
        await using var s = await NewSetupAsync();
        var request = s.RequestPath();

        await s.Browser.PostAsync("/api/oauth/consent/approve", new { request, scopes = new[] { "finance.read" } });
        var code = await s.Client.AuthorizeCodeAsync(s.Browser, request);

        (await OAuthTestClient.ReadTokensAsync(await s.Client.ExchangeCodeAsync(code))).Scope!.Split(' ').ShouldNotContain("finance.write");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheBodyCannotGrantMoreThanWasOffered_NorChooseAFamily()
    {
        await using var s = await NewSetupAsync();
        var request = s.RequestPath("finance.read");

        await s.Browser.PostAsync("/api/oauth/consent/approve", new { request, scopes = new[] { "finance.read", "finance.write", "admin" }, tenantId = Guid.NewGuid(), tid = Guid.NewGuid() });
        var code = await s.Client.AuthorizeCodeAsync(s.Browser, request);

        (await OAuthTestClient.ReadTokensAsync(await s.Client.ExchangeCodeAsync(code))).Scope.ShouldBe("finance.read");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Approving_AnotherRequestThanTheOneAuthorized_DoesNotWork()
    {
        await using var s = await NewSetupAsync();

        await s.Browser.PostAsync("/api/oauth/consent/approve", new { request = s.RequestPath(state: "a") });
        // Same client, same redirect, but a different PKCE challenge: a different request, so a different consent.
        var other = new OAuthTestClient(s.Host).AuthorizeUrl();
        var response = await s.Browser.GetAsync(other);

        response.Headers.Location!.ToString().ShouldStartWith("/consent?request=");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Approve_IsRefused_WithoutEachCsrfLayer()
    {
        await using var s = await NewSetupAsync();
        var token = await s.Browser.FetchCsrfTokenAsync();
        HttpRequestMessage Build(Action<HttpRequestMessage>? tweak = null, bool withToken = true)
        {
            var message = new HttpRequestMessage(HttpMethod.Post, "/api/oauth/consent/approve") { Content = JsonContent.Create(new { request = s.RequestPath() }) };
            message.Headers.TryAddWithoutValidation("Origin", AuthTestHost.Origin);
            message.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
            message.Headers.TryAddWithoutValidation("X-Mottainai-Request", "1");
            if (withToken)
            {
                message.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", token);
            }

            tweak?.Invoke(message);
            return message;
        }

        (await s.Browser.SendAsync(Build(m => m.Headers.Remove("Origin")))).StatusCode.ShouldBe(HttpStatusCode.OK, "Sec-Fetch-Site alone is enough");
        (await s.Browser.SendAsync(Build(m =>
        {
            m.Headers.Remove("Origin");
            m.Headers.Remove("Sec-Fetch-Site");
        }))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Browser.SendAsync(Build(m =>
        {
            m.Headers.Remove("Origin");
            m.Headers.Add("Origin", "https://evil.test");
        }))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Browser.SendAsync(Build(m =>
        {
            m.Headers.Remove("Sec-Fetch-Site");
            m.Headers.Add("Sec-Fetch-Site", "cross-site");
        }))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Browser.SendAsync(Build(m => m.Headers.Remove("X-Mottainai-Request")))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Browser.SendAsync(Build(withToken: false))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Approve_NeedsASession_AndIssuesNoTicket_WithoutOne()
    {
        await using var s = await NewSetupAsync();
        var anonymous = s.Host.NewBrowser();

        var response = await anonymous.PostAsync("/api/oauth/consent/approve", new { request = s.RequestPath() });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Approve_ForAPersonWithoutAFamily_IsRefused()
    {
        await using var s = await NewSetupAsync();
        var lonely = await s.Host.AddUserAsync("google", "lonely-" + Guid.NewGuid());
        var browser = s.Host.NewBrowser();
        await s.Host.OpenSessionAsync(browser, lonely, null);

        var response = await browser.PostAsync("/api/oauth/consent/approve", new { request = s.RequestPath() });

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Deny_SendsTheClientBackToItsRegisteredRedirect_WithTheStateAndTheIssuer()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.PostAsync("/api/oauth/consent/deny", new { request = s.RequestPath(state: "abc 123") });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var redirect = new Uri((await JsonAsync(response)).GetProperty("redirect").GetString()!);
        (redirect.GetLeftPart(UriPartial.Path)).ShouldBe(OAuthTestClient.RedirectUri);
        var query = System.Web.HttpUtility.ParseQueryString(redirect.Query);
        query["error"].ShouldBe("access_denied");
        query["state"].ShouldBe("abc 123");
        query["iss"].ShouldBe(AuthTestHost.Origin + "/");
        query["code"].ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Deny_NeverRedirectsToAnUnregisteredAddress()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.PostAsync("/api/oauth/consent/deny", new { request = s.Client.AuthorizeUrl(redirectUri: "https://evil.test/cb") });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("evil.test/cb?");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheConsentApi_Is404WhenTheKillSwitchIsOff()
    {
        await using var s = await NewSetupAsync();
        s.Host.Factory.Services.GetRequiredService<IOptions<McpOptions>>().Value.Enabled = false;

        (await s.Browser.GetAsync(Setup.Context(s.RequestPath()))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await s.Browser.PostAsync("/api/oauth/consent/approve", new { request = s.RequestPath() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await s.Browser.PostAsync("/api/oauth/consent/deny", new { request = s.RequestPath() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheApprovalIsAudited_WithTheClientAndScopeNames_ButNoUrlsOrChallenge()
    {
        await using var s = await NewSetupAsync();
        var request = s.RequestPath();
        await s.Browser.PostAsync("/api/oauth/consent/approve", new { request });
        await s.Client.AuthorizeCodeAsync(s.Browser, request);

        using (s.Host.Database.AsTenant(s.Family.TenantId))
        {
            await using var db = s.Host.Database.NewContext();
            var entry = db.AuditLog.Single(a => a.Action == "mcp.consent.granted");
            entry.UserId.ShouldBe(s.Family.OwnerUserId);
            using var details = JsonDocument.Parse(entry.Details!);
            details.RootElement.GetProperty("origin").GetString().ShouldBe("Mcp");
            details.RootElement.GetProperty("client").GetString().ShouldBe("mcp-test-client");
            entry.Details!.ShouldNotContain("http");
            entry.Details!.ShouldNotContain("code_challenge");
        }
    }
}
