using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>The authorisation server of S9 against the real host: the order of the flow, what a consent ticket must match, and what a token is good for.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class AuthorizationServerTests(PostgresFixture postgres)
{
    private sealed record Setup(AuthTestHost Host, Family Family, TestBrowser Browser, OAuthTestClient Client) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Host.DisposeAsync();
    }

    private async Task<Setup> NewSetupAsync(IReadOnlyDictionary<string, string?>? settings = null)
    {
        var host = await AuthTestHost.CreateAsync(postgres, settings);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);
        await OAuthTestClient.RegisterClientAsync(host);
        return new Setup(host, family, browser, new OAuthTestClient(host));
    }

    private static string Location(HttpResponseMessage response) => response.Headers.Location!.ToString();

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Authorize_WithoutASession_SendsThePersonToSignIn_AndBackToTheSameRequest()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Host.NewBrowser().GetAsync(s.Client.AuthorizeUrl());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = Location(response);
        location.ShouldStartWith("/login?returnUrl=");
        Uri.UnescapeDataString(location["/login?returnUrl=".Length..]).ShouldBe(s.Client.AuthorizeUrl());
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Authorize_WithASessionButNoConsent_AsksForConsent()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        Location(response).ShouldStartWith("/consent?request=");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Authorize_PromptNone_AnswersTheClientInsteadOfRedirectingToAPage()
    {
        await using var s = await NewSetupAsync();

        var signedOut = await s.Host.NewBrowser().GetAsync(s.Client.AuthorizeUrl().Replace("&state=", "&prompt=none&state="));
        var noConsent = await s.Browser.GetAsync(s.Client.AuthorizeUrl().Replace("&state=", "&prompt=none&state="));

        Location(signedOut).ShouldContain("error=login_required");
        Location(noConsent).ShouldContain("error=consent_required");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AValidConsent_IssuesACode_AndTheCodeBuysAnAudienceBoundToken()
    {
        await using var s = await NewSetupAsync();

        var tokens = await s.Client.ConnectAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId);

        tokens.RefreshToken.ShouldNotBeNull();
        tokens.Scope!.Split(' ').ShouldBe(["finance.read", "finance.write", "offline_access"], ignoreOrder: true);
        // Encrypted by default: the family's tenant id is not readable from outside.
        tokens.AccessToken.Split('.').Length.ShouldBe(5);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheConsentTicket_IsSingleUse()
    {
        await using var s = await NewSetupAsync();
        await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId);

        var first = await s.Browser.GetAsync(s.Client.AuthorizeUrl());
        var second = await s.Browser.GetAsync(s.Client.AuthorizeUrl());

        Location(first).ShouldStartWith(OAuthTestClient.RedirectUri);
        Location(second).ShouldStartWith("/consent?request=");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATicketOnlyMatchesTheRequestItWasMintedFor()
    {
        await using var s = await NewSetupAsync();
        await OAuthTestClient.RegisterClientAsync(s.Host, "other-client", "https://other.test/cb");
        var other = await s.Host.AddUserAsync("google", "other-person");
        var challenges = new Dictionary<string, Func<Task>>
        {
            ["another client"] = () => s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, clientId: "other-client"),
            ["another redirect"] = () => s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, redirectUri: "https://other.test/cb"),
            ["another challenge"] = () => s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, challenge: "x" + s.Client.Challenge[1..]),
            ["another person"] = () => s.Client.GiveConsentAsync(s.Browser, other, s.Family.TenantId),
            ["another family"] = () => s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, Guid.NewGuid()),
        };

        foreach (var (name, mint) in challenges)
        {
            await mint();
            var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl());
            Location(response).ShouldStartWith("/consent?request=", customMessage: name);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheScopesGranted_AreTheOnesTheTicketHolds_NotWhatTheRequestAsksFor()
    {
        await using var s = await NewSetupAsync();

        var tokens = await s.Client.ConnectAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, scopes: "finance.read");

        tokens.Scope.ShouldBe("finance.read");
        tokens.RefreshToken.ShouldBeNull("offline_access was not granted");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AConsentWithoutRead_IsRefused()
    {
        await using var s = await NewSetupAsync();
        await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, scopes: "finance.write");

        var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl("finance.write"));

        Location(response).ShouldContain("error=access_denied");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARequestForAScopeTheClientNeverRegistered_IsRefusedByOpenIddict()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl("finance.read admin"));

        response.Headers.Location?.ToString().ShouldNotContain("code=");
        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("https://claude.test/api/mcp/auth_callback/")]
    [InlineData("https://claude.test/api/mcp/other")]
    [InlineData("http://claude.test/api/mcp/auth_callback")]
    public async Task ARedirectUri_ThatIsNotRegisteredExactly_IsRefusedAndNeverFollowed(string redirectUri)
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl(redirectUri: redirectUri));

        // OpenIddict renders the error itself rather than redirecting to an unverified address.
        response.Headers.Location?.ToString().ShouldNotStartWith(redirectUri);
        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ALoopbackRedirect_MatchesOnAnyPort_ButNotOnAnotherPathOrHost()
    {
        await using var s = await NewSetupAsync();
        await OAuthTestClient.RegisterClientAsync(s.Host, "claude-code", "http://localhost/callback", "http://127.0.0.1/callback");

        foreach (var uri in new[] { "http://localhost:3118/callback", "http://127.0.0.1:49152/callback" })
        {
            await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId, clientId: "claude-code", redirectUri: uri);
            var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl(clientId: "claude-code", redirectUri: uri));
            Location(response).ShouldStartWith(uri + "?code=");
        }

        foreach (var uri in new[] { "http://localhost:3118/other", "http://evil.test:3118/callback", "https://localhost:3118/callback" })
        {
            var response = await s.Browser.GetAsync(s.Client.AuthorizeUrl(clientId: "claude-code", redirectUri: uri));
            response.Headers.Location?.ToString().ShouldNotStartWith(uri);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACode_CannotBeExchangedWithoutItsVerifier_NorTwice()
    {
        await using var s = await NewSetupAsync();
        await s.Client.GiveConsentAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId);
        var code = await s.Client.AuthorizeCodeAsync(s.Browser);

        (await s.Client.ExchangeCodeAsync(code, verifier: "not-the-verifier-not-the-verifier-not-the-verifier")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        // The failed attempt must not have spent a code that only its owner can redeem; the good exchange still works once.
        (await s.Client.ExchangeCodeAsync(code)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await s.Client.ExchangeCodeAsync(code)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARefreshToken_Rotates_AndAReplayedOneKillsTheConnection()
    {
        await using var s = await NewSetupAsync(new Dictionary<string, string?> { ["Mcp:RefreshReuseLeeway"] = "00:00:00" });
        var first = await s.Client.ConnectAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId);

        var rotated = await s.Client.RefreshAsync(first.RefreshToken!);
        rotated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var second = await OAuthTestClient.ReadTokensAsync(rotated);
        second.RefreshToken.ShouldNotBe(first.RefreshToken);

        // Replaying the old refresh token (the leeway is zero here) is theft: the whole chain is revoked, the new token included.
        var replay = await s.Client.RefreshAsync(first.RefreshToken!);
        replay.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await s.Client.RefreshAsync(second.RefreshToken!)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Refresh_ReprovesMembership_SoARemovedMemberCannotRefresh()
    {
        await using var s = await NewSetupAsync();
        var newcomer = await s.Host.AddUserAsync("google", "newcomer-" + Guid.NewGuid());
        using (s.Host.Database.AsTenant(s.Family.TenantId))
        {
            await using var db = s.Host.Database.NewContext();
            db.TenantMembers.Add(new Web.Domain.Entities.TenantMember { UserId = newcomer, Role = Web.Domain.Enums.MemberRole.Member });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var memberBrowser = s.Host.NewBrowser();
        await s.Host.OpenSessionAsync(memberBrowser, newcomer, s.Family.TenantId);
        var tokens = await s.Client.ConnectAsync(memberBrowser, newcomer, s.Family.TenantId);

        await RemoveMembershipAsync(s, newcomer);

        var refresh = await s.Client.RefreshAsync(tokens.RefreshToken!);
        refresh.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refresh.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("invalid_grant");
    }

    private static async Task RemoveMembershipAsync(Setup s, Guid userId)
    {
        using var scope = s.Host.Database.AsTenant(s.Family.TenantId);
        await using var db = s.Host.Database.NewContext();
        db.TenantMembers.Remove(db.TenantMembers.Single(m => m.UserId == userId));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheKillSwitch_RefusesAuthorisationAndRefresh_AndTheMetadataDisappears()
    {
        await using var s = await NewSetupAsync();
        var tokens = await s.Client.ConnectAsync(s.Browser, s.Family.OwnerUserId, s.Family.TenantId);
        s.Host.Factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<McpOptions>>().Value.Enabled = false;

        var authorize = await s.Browser.GetAsync(s.Client.AuthorizeUrl());
        var refresh = await s.Client.RefreshAsync(tokens.RefreshToken!);
        var metadata = await s.Browser.GetAsync("/.well-known/oauth-protected-resource/mcp");
        var serverMetadata = await s.Browser.GetAsync("/.well-known/oauth-authorization-server");
        var openIdMetadata = await s.Browser.GetAsync("/.well-known/openid-configuration");

        Location(authorize).ShouldContain("error=invalid_client");
        refresh.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        metadata.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        serverMetadata.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        openIdMetadata.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TokenEndpoint_OnlyKnowsTheCodeAndRefreshGrants()
    {
        await using var s = await NewSetupAsync();

        var credentials = await s.Client.TokenAsync([new("grant_type", "client_credentials"), new("client_id", OAuthTestClient.ClientId)]);
        var jwtBearer = await s.Client.TokenAsync([new("grant_type", "urn:ietf:params:oauth:grant-type:jwt-bearer"), new("assertion", "x"), new("client_id", OAuthTestClient.ClientId)]);

        credentials.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        jwtBearer.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/.well-known/oauth-authorization-server")]
    [InlineData("/.well-known/openid-configuration")]
    public async Task Metadata_NamesEveryEndpointOnThePublicOrigin_WhateverHostTheRequestArrivedOn(string path)
    {
        // Behind Front Door the app sees its own container address as the host. If an endpoint were built from it, Claude would send the browser to that address, where the
        // sign-in cookies of the public site do not exist and the person would be dropped on the home screen instead of returning to the client.
        await using var s = await NewSetupAsync();
        var browser = s.Host.NewBrowser();
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Host = "ca-web.internal-host.test";

        var metadata = await TestBrowser.ReadJsonAsync(await browser.SendAsync(request));

        // Every URL in the document, not a list of the ones we know about: a new endpoint OpenIddict names from the request host would be caught too.
        var urls = metadata.EnumerateObject().Where(p => p.Value.ValueKind == System.Text.Json.JsonValueKind.String && p.Value.GetString()!.StartsWith("http", StringComparison.Ordinal)).ToList();
        urls.Select(p => p.Name).ShouldContain("jwks_uri");
        foreach (var url in urls)
        {
            url.Value.GetString().ShouldStartWith(AuthTestHost.Origin + "/", Case.Sensitive, url.Name);
        }

        metadata.GetProperty("authorization_endpoint").GetString().ShouldBe(AuthTestHost.Origin + "/oauth/authorize");
        metadata.GetProperty("token_endpoint").GetString().ShouldBe(AuthTestHost.Origin + "/oauth/token");
        metadata.GetProperty("revocation_endpoint").GetString().ShouldBe(AuthTestHost.Origin + "/oauth/revoke");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Metadata_AdvertisesWhatClaudeLooksFor()
    {
        await using var s = await NewSetupAsync();
        var browser = s.Host.NewBrowser();

        var asMetadata = await TestBrowser.ReadJsonAsync(await browser.GetAsync("/.well-known/oauth-authorization-server"));
        var prm = await TestBrowser.ReadJsonAsync(await browser.GetAsync("/.well-known/oauth-protected-resource/mcp"));
        var prmRoot = await TestBrowser.ReadJsonAsync(await browser.GetAsync("/.well-known/oauth-protected-resource"));

        asMetadata.GetProperty("issuer").GetString().ShouldBe(AuthTestHost.Origin + "/");
        asMetadata.GetProperty("code_challenge_methods_supported").EnumerateArray().Select(e => e.GetString()).ShouldBe(["S256"]);
        asMetadata.GetProperty("token_endpoint_auth_methods_supported").EnumerateArray().Select(e => e.GetString()).ShouldContain("none");
        asMetadata.GetProperty("grant_types_supported").EnumerateArray().Select(e => e.GetString()).ShouldBe(["authorization_code", "refresh_token"], ignoreOrder: true);
        asMetadata.GetProperty("authorization_response_iss_parameter_supported").GetBoolean().ShouldBeTrue();
        asMetadata.GetProperty("scopes_supported").EnumerateArray().Select(e => e.GetString()).ShouldBeSubsetOf(["openid", "finance.read", "finance.write", "market.read", "investment.write", "offline_access"]);
        asMetadata.GetProperty("scopes_supported").EnumerateArray().Select(e => e.GetString()).ShouldContain("finance.read");
        asMetadata.GetProperty("authorization_endpoint").GetString().ShouldBe(AuthTestHost.Origin + "/oauth/authorize");

        foreach (var document in new[] { prm, prmRoot })
        {
            document.GetProperty("resource").GetString().ShouldBe(OAuthTestClient.Resource);
            document.GetProperty("authorization_servers").EnumerateArray().Select(e => e.GetString()).ShouldBe([AuthTestHost.Origin + "/"]);
            document.GetProperty("bearer_methods_supported").EnumerateArray().Select(e => e.GetString()).ShouldBe(["header"]);
        }
    }
}
