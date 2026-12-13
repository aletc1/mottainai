using System.Net;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>Account → Connected apps: a person sees and ends only their own connections, and ending one is felt on the very next call and refresh.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ConnectedAppsTests(PostgresFixture postgres)
{
    private sealed record Person(Guid UserId, TestBrowser Browser, OAuthTestClient Client, OAuthTestClient.Tokens Tokens);

    private sealed record World(AuthTestHost Host, Family Family, Person Owner, Person Newcomer) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Host.DisposeAsync();

        public async Task<HttpStatusCode> McpAsync(Person person)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/mcp");
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + person.Tokens.AccessToken);
            return (await new TestBrowser(Host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false })).SendAsync(request)).StatusCode;
        }
    }

    private async Task<World> NewWorldAsync()
    {
        var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var newcomerId = await host.AddUserAsync("google", "newcomer-" + Guid.NewGuid());
        using (host.Database.AsTenant(family.TenantId))
        {
            await using var db = host.Database.NewContext();
            db.TenantMembers.Add(new TenantMember { UserId = newcomerId, Role = MemberRole.Member });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await OAuthTestClient.RegisterClientAsync(host);
        async Task<Person> ConnectAsync(Guid userId)
        {
            var browser = host.NewBrowser();
            await host.OpenSessionAsync(browser, userId, family.TenantId);
            var client = new OAuthTestClient(host);
            return new Person(userId, browser, client, await client.ConnectAsync(browser, userId, family.TenantId));
        }

        return new World(host, family, await ConnectAsync(family.OwnerUserId), await ConnectAsync(newcomerId));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APersonSeesOnlyTheirOwnConnections_WithWhatTheyGranted_AndNoTokens()
    {
        await using var w = await NewWorldAsync();

        var response = await w.Owner.Browser.GetAsync("/api/account/connected-apps");
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var apps = System.Text.Json.JsonDocument.Parse(body).RootElement.EnumerateArray().ToList();
        apps.Count.ShouldBe(1);
        apps[0].GetProperty("clientHost").GetString().ShouldBe("claude.test");
        apps[0].GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).ShouldContain("finance.write");
        apps[0].GetProperty("connectedAt").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        body.ShouldNotContain("eyJ");
        body.ShouldNotContain(w.Owner.Tokens.AccessToken);
        body.ShouldNotContain(w.Owner.Tokens.RefreshToken!);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Revoking_EndsThatConnectionAtOnce_OnTheNextCallAndTheNextRefresh_AndAuditsIt()
    {
        await using var w = await NewWorldAsync();
        (await w.McpAsync(w.Owner)).ShouldNotBe(HttpStatusCode.Unauthorized);
        var id = System.Text.Json.JsonDocument.Parse(await (await w.Owner.Browser.GetAsync("/api/account/connected-apps")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .RootElement[0].GetProperty("id").GetString();

        var revoke = await w.Owner.Browser.PostAsync($"/api/account/connected-apps/{id}/revoke");

        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await w.McpAsync(w.Owner)).ShouldBe(HttpStatusCode.Unauthorized);
        (await w.Owner.Client.RefreshAsync(w.Owner.Tokens.RefreshToken!)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await (await w.Owner.Browser.GetAsync("/api/account/connected-apps")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("[]");
        (await w.McpAsync(w.Newcomer)).ShouldNotBe(HttpStatusCode.Unauthorized, "the other member's connection is untouched");

        var audited = await w.Host.CountAsync(db => db.AuditLog.Where(a => a.Action == "mcp.connection.revoked" && a.UserId == w.Owner.UserId));
        audited.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANonExistentOrAnotherPersonsConnection_Is404_AndNothingChanges()
    {
        await using var w = await NewWorldAsync();
        var ownersId = System.Text.Json.JsonDocument.Parse(await (await w.Owner.Browser.GetAsync("/api/account/connected-apps")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .RootElement[0].GetProperty("id").GetString();

        (await w.Newcomer.Browser.PostAsync($"/api/account/connected-apps/{ownersId}/revoke")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await w.Newcomer.Browser.PostAsync($"/api/account/connected-apps/{Guid.NewGuid()}/revoke")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await w.Newcomer.Browser.PostAsync("/api/account/connected-apps/not-an-id/revoke")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await w.McpAsync(w.Owner)).ShouldNotBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheConnectedAppsApi_NeedsASession_AndAnUnsafeCallNeedsTheCsrfLayers()
    {
        await using var w = await NewWorldAsync();
        using var anonymous = w.Host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri(AuthTestHost.Origin), AllowAutoRedirect = false });

        (await anonymous.GetAsync("/api/account/connected-apps", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync($"/api/account/connected-apps/{Guid.NewGuid()}/revoke", null, TestContext.Current.CancellationToken)).StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RemovingAMember_EndsTheirConnections_AndOnlyTheirs()
    {
        await using var w = await NewWorldAsync();
        (await w.McpAsync(w.Newcomer)).ShouldNotBe(HttpStatusCode.Unauthorized);

        var removed = await w.Owner.Browser.DeleteAsync($"/api/members/{w.Newcomer.UserId}");

        removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await w.McpAsync(w.Newcomer)).ShouldBe(HttpStatusCode.Unauthorized);
        (await w.Newcomer.Client.RefreshAsync(w.Newcomer.Tokens.RefreshToken!)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await w.McpAsync(w.Owner)).ShouldNotBe(HttpStatusCode.Unauthorized);
    }
}
