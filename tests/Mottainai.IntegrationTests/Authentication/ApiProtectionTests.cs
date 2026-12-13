using System.Net;
using System.Net.Http.Json;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Authentication;

[Collection(PostgresCollectionDefinition.Name)]
public class ApiProtectionTests(PostgresFixture postgres)
{
    private async Task<(AuthTestHost Host, Family Family, TestBrowser Owner)> OwnerAsync(IReadOnlyDictionary<string, string?>? settings = null)
    {
        var host = await AuthTestHost.CreateAsync(postgres, settings);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);
        return (host, family, owner);
    }

    private static HttpRequestMessage Post(string path, string? token, Action<HttpRequestMessage>? tweak = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { role = "Member", emailHint = (string?)null }) };
        request.Headers.TryAddWithoutValidation("Origin", AuthTestHost.Origin);
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
        request.Headers.TryAddWithoutValidation("X-Mottainai-Request", "1");
        if (token is not null)
        {
            request.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", token);
        }

        tweak?.Invoke(request);
        return request;
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/api/members")]
    [InlineData("/api/invitations")]
    [InlineData("/api/admin/tenants")]
    [InlineData("/auth/me")]
    public async Task AnUnauthenticatedApiCall_Is401Json_NeverARedirect(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var response = await host.NewBrowser().GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnauthenticatedWrite_IsAlso401Json()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var browser = host.NewBrowser();

        var response = await browser.PostAsync("/api/invitations", new { role = "Member", emailHint = (string?)null });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyTheConfiguredProviders_AreOffered()
    {
        await using var none = await AuthTestHost.CreateAsync(postgres);
        (await (await none.NewBrowser().GetAsync("/auth/providers")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("{\"providers\":[]}");

        await using var googleOnly = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?>
        {
            ["Auth:Google:ClientId"] = "client-id",
            ["Auth:Google:ClientSecret"] = "client-secret",
            ["Auth:Google:Authority"] = "https://accounts.google.com",
        });
        var response = await googleOnly.NewBrowser().GetAsync("/auth/providers");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("{\"providers\":[\"google\"]}");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnknownServerPath_StaysA404ForEveryone()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        (await host.NewBrowser().GetAsync("/api/does-not-exist")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await host.NewBrowser().GetAsync("/auth/does-not-exist")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWrite_WithEveryProtection_Succeeds()
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;

        var response = await owner.SendAsync(Post("/api/invitations", await owner.FetchCsrfTokenAsync()));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWrite_WithoutTheCustomHeader_IsRejected()
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;

        var response = await owner.SendAsync(Post("/api/invitations", await owner.FetchCsrfTokenAsync(), r => r.Headers.Remove("X-Mottainai-Request")));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("https://evil.example")]
    [InlineData("null")]
    [InlineData("http://mottainai.test")]
    public async Task AWrite_WithAForeignOrigin_IsRejected(string origin)
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;

        var response = await owner.SendAsync(Post("/api/invitations", await owner.FetchCsrfTokenAsync(), r =>
        {
            r.Headers.Remove("Origin");
            r.Headers.TryAddWithoutValidation("Origin", origin);
        }));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("cross-site")]
    [InlineData("same-site")]
    [InlineData("none")]
    public async Task AWrite_FlaggedByTheBrowserAsNotSameOrigin_IsRejected(string site)
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;

        var response = await owner.SendAsync(Post("/api/invitations", await owner.FetchCsrfTokenAsync(), r =>
        {
            r.Headers.Remove("Sec-Fetch-Site");
            r.Headers.TryAddWithoutValidation("Sec-Fetch-Site", site);
        }));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWrite_WithNeitherOriginNorFetchMetadata_IsRejected()
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;

        var response = await owner.SendAsync(Post("/api/invitations", await owner.FetchCsrfTokenAsync(), r =>
        {
            r.Headers.Remove("Origin");
            r.Headers.Remove("Sec-Fetch-Site");
        }));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWrite_WithoutTheAntiforgeryToken_Is400()
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;
        await owner.FetchCsrfTokenAsync(); // the cookie half exists, the header half is missing

        var response = await owner.SendAsync(Post("/api/invitations", token: null));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWrite_WithAnotherPersonsAntiforgeryToken_Is400()
    {
        var (host, family, owner) = await OwnerAsync();
        await using var _ = host;
        var member = host.NewBrowser();
        await host.OpenSessionAsync(member, family.MemberUserId, family.TenantId);
        var membersToken = await member.FetchCsrfTokenAsync();

        // The token is bound to the person it was issued to.
        var response = await owner.SendAsync(Post("/api/invitations", membersToken));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetEndpoints_HaveNoSideEffects()
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;
        var before = await host.Database.ScalarAsync<long>("SELECT (SELECT count(*) FROM invitations) + (SELECT count(*) FROM tenant_members) + (SELECT count(*) FROM audit_log)");

        foreach (var path in new[] { "/api/members", "/api/invitations", "/auth/me", "/auth/csrf" })
        {
            (await owner.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await host.Database.ScalarAsync<long>("SELECT (SELECT count(*) FROM invitations) + (SELECT count(*) FROM tenant_members) + (SELECT count(*) FROM audit_log)")).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAuthEndpointsAreRateLimited_AndSoAreTheProviderCallbacks()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?> { ["Auth:AuthRequestsPerMinute"] = "3" });
        var browser = host.NewBrowser();

        for (var i = 0; i < 3; i++)
        {
            (await browser.GetAsync("/auth/providers")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var limited = await browser.GetAsync("/auth/providers");
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");

        // The callback is answered inside the authentication middleware, so only the global limiter can see it: it shares the same budget.
        (await browser.GetAsync("/auth/callback/google?code=x&state=y")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        // Other paths are untouched.
        (await browser.GetAsync("/api/health")).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task InvitationEndpoints_HaveATighterLimit()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?> { ["Auth:InvitationRequestsPerMinute"] = "2" });
        var browser = host.NewBrowser();

        (await browser.PostAsync("/auth/invitation", new { token = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await browser.PostAsync("/auth/invitation", new { token = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await browser.PostAsync("/auth/invitation", new { token = "x" })).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task LoggingOut_KillsTheSession_ServerSide()
    {
        var (host, family, owner) = await OwnerAsync();
        await using var _ = host;
        var stolen = owner.Cookies[TestBrowser.SessionCookie];

        (await owner.PostAsync("/auth/logout")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await host.SessionsOfAsync(family.OwnerUserId)).ShouldBe(0);
        // A copy of the cookie taken before logout is dead too: revocation is on the server, not in the cookie.
        var thief = host.NewBrowser();
        thief.SetCookie(TestBrowser.SessionCookie, stolen);
        (await thief.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SigningOutEverywhere_RevokesEveryDevice()
    {
        var (host, family, phone) = await OwnerAsync();
        await using var _ = host;
        var laptop = host.NewBrowser();
        await host.OpenSessionAsync(laptop, family.OwnerUserId, family.TenantId);
        (await host.SessionsOfAsync(family.OwnerUserId)).ShouldBe(2);

        (await phone.PostAsync("/auth/logout-all")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await host.SessionsOfAsync(family.OwnerUserId)).ShouldBe(0);
        (await laptop.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'auth.logout_all'")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASessionPastItsAbsoluteMaximum_IsRejected_EvenIfActive()
    {
        var (host, family, owner) = await OwnerAsync();
        await using var _ = host;
        await host.Database.ExecuteAsync("UPDATE auth_sessions SET absolute_expires_at = now() - interval '1 minute'");

        (await owner.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.SessionsOfAsync(family.OwnerUserId)).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnIdleSession_IsRejected()
    {
        var (host, _, owner) = await OwnerAsync();
        await using var _ = host;
        await host.Database.ExecuteAsync("UPDATE auth_sessions SET expires_at = now() - interval '1 minute'");

        (await owner.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACookieThatIsNotASessionId_IsRejected()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var browser = host.NewBrowser();
        browser.SetCookie(TestBrowser.SessionCookie, "not-a-real-cookie");

        (await browser.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSessionTicket_HoldsOnlyOurIds_NotProviderClaims()
    {
        var (host, family, _) = await OwnerAsync();
        await using var _ = host;
        // The ticket is Data-Protected, but even its row has no provider data to protect: the table only has ids, the ticket and times.
        var columns = await host.Database.ScalarAsync<string>("SELECT string_agg(column_name, ',' ORDER BY column_name) FROM information_schema.columns WHERE table_name = 'auth_sessions'");
        columns.ShouldBe("absolute_expires_at,created_at,expires_at,id,ticket,user_id");
        (await host.SessionsOfAsync(family.OwnerUserId)).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLocalInsecureMode_RefusesToStart_UnlessTheOriginIsLocalhost()
    {
        // The mock-provider mode (plain http, no __Host- antiforgery cookie) must never be reachable on a deployed origin by a stray setting.
        await using var host = await AuthTestHost.CreateAsync(postgres, new Dictionary<string, string?> { ["Auth:AllowInsecureProviders"] = "true" });

        Should.Throw<Exception>(() => host.NewBrowser()).ToString().ShouldContain("AllowInsecureProviders");
    }
}
