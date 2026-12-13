using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Infrastructure.OAuth;
using OpenIddict.Abstractions;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>Audience isolation in both directions, with real tokens from the real authorisation server (ADR 0014), and the ways a connection stops working.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class McpGuardTests(PostgresFixture postgres)
{
    private sealed record Setup(AuthTestHost Host, Family Family, TestBrowser Browser, OAuthTestClient Client, OAuthTestClient.Tokens Tokens) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Host.DisposeAsync();

        public Task<HttpResponseMessage> CallMcpAsync(string? token = null, string path = "/mcp")
        {
            var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + (token ?? Tokens.AccessToken));
            return new TestBrowser(Host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false })).SendAsync(request);
        }
    }

    private async Task<Setup> NewSetupAsync(Guid? asUser = null)
    {
        var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var user = asUser ?? family.OwnerUserId;
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, user, family.TenantId);
        await OAuthTestClient.RegisterClientAsync(host);
        var client = new OAuthTestClient(host);
        return new Setup(host, family, browser, client, await client.ConnectAsync(browser, user, family.TenantId));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATokenFromTheServer_GetsPastTheGuard()
    {
        await using var s = await NewSetupAsync();

        var response = await s.CallMcpAsync();

        // A bare GET is not a valid MCP request, whatever the server answers: what matters is that the guard neither challenged nor refused it.
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NoToken_IsChallenged_WithThePointerClaudeFollows()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Host.NewBrowser().GetAsync("/mcp");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().ShouldContain("resource_metadata=\"" + AuthTestHost.Origin + "/.well-known/oauth-protected-resource/mcp\"");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheBrowserSession_IsNotAnAccessToken_ForMcp()
    {
        await using var s = await NewSetupAsync();

        var response = await s.Browser.GetAsync("/mcp");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMcpToken_IsRefusedOnTheRestApiAndOnAuth_Whatever_TheRoute()
    {
        await using var s = await NewSetupAsync();

        foreach (var path in new[] { "/api/members", "/api/transactions", "/api/accounts", "/auth/me", "/api/change-sets" })
        {
            var response = await s.CallMcpAsync(path: path);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("bearer-not-accepted");
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AGarbageToken_Is401InvalidToken_AndNeverEchoed()
    {
        await using var s = await NewSetupAsync();

        var response = await s.CallMcpAsync("eyJhbGciOiJSUzI1NiJ9.garbage.garbage");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var text = response.Headers.WwwAuthenticate + await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        text.ShouldNotContain("garbage");
        text.ShouldNotContain("eyJ");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARevokedConnection_StopsWorkingOnTheNextCall()
    {
        await using var s = await NewSetupAsync();
        (await s.CallMcpAsync()).StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);

        using (var scope = s.Host.Factory.Services.CreateScope())
        {
            var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
            var all = new List<object>();
            await foreach (var authorization in authorizations.ListAsync(null, null, TestContext.Current.CancellationToken))
            {
                all.Add(authorization);
            }

            foreach (var authorization in all)
            {
                (await authorizations.TryRevokeAsync(authorization, TestContext.Current.CancellationToken)).ShouldBeTrue();
                (await authorizations.GetStatusAsync(authorization, TestContext.Current.CancellationToken)).ShouldBe("revoked");
            }
        }

        var response = await s.CallMcpAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().ShouldContain("revoked");
        (await s.Client.RefreshAsync(s.Tokens.RefreshToken!)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RevokingThroughTheRevocationEndpoint_EndsTheWholeConnection_AccessTokenIncluded()
    {
        await using var s = await NewSetupAsync();

        var revoke = await s.Client.TokenAsync([]);
        revoke.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var client = s.Host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin) });
        var response = await client.PostAsync("/oauth/revoke", new FormUrlEncodedContent([new("token", s.Tokens.RefreshToken!), new("client_id", OAuthTestClient.ClientId)]), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        (await s.CallMcpAsync()).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARemovedMember_LosesMcpAtOnce_EvenWithAValidToken()
    {
        var host = await AuthTestHost.CreateAsync(postgres);
        await using var _ = host;
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var newcomer = await host.AddUserAsync("google", "newcomer-" + Guid.NewGuid());
        using (host.Database.AsTenant(family.TenantId))
        {
            await using var db = host.Database.NewContext();
            db.TenantMembers.Add(new Web.Domain.Entities.TenantMember { UserId = newcomer, Role = Web.Domain.Enums.MemberRole.Member });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, newcomer, family.TenantId);
        await OAuthTestClient.RegisterClientAsync(host);
        var client = new OAuthTestClient(host);
        var tokens = await client.ConnectAsync(browser, newcomer, family.TenantId);
        var setup = new Setup(host, family, browser, client, tokens);
        (await setup.CallMcpAsync()).StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);

        using (host.Database.AsTenant(family.TenantId))
        {
            await using var db = host.Database.NewContext();
            db.TenantMembers.Remove(db.TenantMembers.Single(m => m.UserId == newcomer));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var response = await setup.CallMcpAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().ShouldContain("resource_metadata");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheKillSwitch_MakesMcpAPlain404()
    {
        await using var s = await NewSetupAsync();
        s.Host.Factory.Services.GetRequiredService<IOptions<McpOptions>>().Value.Enabled = false;

        var response = await s.CallMcpAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.Contains("WWW-Authenticate").ShouldBeFalse();
    }
}
