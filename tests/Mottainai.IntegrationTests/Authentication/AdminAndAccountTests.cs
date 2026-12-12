using System.Net;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Authentication;

[Collection(PostgresCollectionDefinition.Name)]
public class AdminAndAccountTests(PostgresFixture postgres)
{
    private static async Task<TestBrowser> SignInAdminAsync(AuthTestHost host)
    {
        var admin = host.NewBrowser();
        (await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-admin", AuthTestHost.AdminEmail), admin)).SignedIn.ShouldBeTrue();
        return admin;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APlatformAdminWithoutAFamily_UsesAdminButNeverReachesTenantData()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "someone-elses");
        var admin = await SignInAdminAsync(host);

        (await admin.GetAsync("/api/admin/tenants")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
        // Every tenant-data endpoint needs a family: the administrator has none.
        (await admin.GetAsync("/api/members")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await admin.GetAsync("/api/invitations")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await admin.DeleteAsync($"/api/members/{family.MemberUserId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheConnectorKeyDiagnostic_NeedsASignedInPlatformAdmin()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        (await host.NewBrowser().PostAsync("/api/admin/diagnostics/connector-key")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheConnectorKeyDiagnostic_WithoutAKeyVault_SaysSoAndReturnsOnlyTechnicalFields()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var admin = await SignInAdminAsync(host);

        var response = await admin.PostAsync("/api/admin/diagnostics/connector-key");
        var json = await TestBrowser.ReadJsonAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        json.EnumerateObject().Select(p => p.Name).Order().ShouldBe(["created", "createMs", "deleted", "deleteMs", "failure", "jwtSigned", "signMs", "verified"]);
        json.GetProperty("created").GetBoolean().ShouldBeFalse();
        json.GetProperty("failure").GetString().ShouldBe("KEY_VAULT_NOT_CONFIGURED");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheTenantListing_IsMetadataOnly()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await TenantTestData.CreateFamilyAsync(host.Database, "family-a");
        var admin = await SignInAdminAsync(host);

        var response = await admin.GetAsync("/api/admin/tenants");
        var json = await TestBrowser.ReadJsonAsync(response);

        json.GetArrayLength().ShouldBe(1);
        json[0].EnumerateObject().Select(p => p.Name).Order().ShouldBe(["createdAt", "id", "memberCount", "name", "pendingInvitations"]);
        json[0].GetProperty("memberCount").GetInt32().ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdminCreatesAFamilyAsItsOwner_AndSeesItImmediately_WithoutSigningInAgain()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var admin = await SignInAdminAsync(host);

        var created = await admin.PostAsync("/api/admin/tenants", new { name = "  Casa  ", owner = "Me" });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var me = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/auth/me"));
        me.GetProperty("tenant").GetProperty("name").GetString().ShouldBe("Casa");
        me.GetProperty("role").GetString().ShouldBe("Owner");
        me.GetProperty("platformAdmin").GetBoolean().ShouldBeTrue();
        (await admin.GetAsync("/api/members")).StatusCode.ShouldBe(HttpStatusCode.OK);
        // One person, one family.
        (await admin.PostAsync("/api/admin/tenants", new { name = "Otra", owner = "Me" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM categories")).ShouldBeGreaterThan(50); // the category template was copied in
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdminCanCreateAFamilyForSomeoneElse_WithAnOwnerInvitation_AndRevokeIt()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var admin = await SignInAdminAsync(host);

        var created = await admin.PostAsync("/api/admin/tenants", new { name = "Casa", owner = "Invite" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var json = await TestBrowser.ReadJsonAsync(created);
        var invitation = json.GetProperty("ownerInvitation");
        invitation.GetProperty("role").GetString().ShouldBe("Owner");
        invitation.GetProperty("link").GetString().ShouldStartWith(AuthTestHost.Origin + "/invite#");
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM tenant_members")).ShouldBe(0);

        var tenantId = json.GetProperty("tenantId").GetGuid();
        var invitationId = invitation.GetProperty("id").GetGuid();
        (await admin.DeleteAsync($"/api/admin/tenants/{tenantId}/invitations/{invitationId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM invitations WHERE revoked_at IS NOT NULL")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFamilyMember_CannotUseTheAdminEndpoints()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);

        (await owner.GetAsync("/api/admin/tenants")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await owner.PostAsync("/api/admin/tenants", new { name = "x", owner = "Me" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APersonCanLinkASecondProvider_OnlyFromTheirOwnSession_AndOnlyAnUnknownIdentity()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        await host.AddLoginAsync(family.OwnerUserId, "google", "g-owner");
        await host.AddLoginAsync(family.MemberUserId, "google", "g-member");
        var owner = host.NewBrowser();
        var member = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);
        await host.OpenSessionAsync(member, family.MemberUserId, family.TenantId);

        (await owner.PostAsync("/auth/link", new { provider = "microsoft" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var intent = host.ConsumeIntent(owner);
        intent.ShouldBe("link|" + family.OwnerUserId);

        var microsoft = AuthTestHost.MicrosoftClaims("11111111-2222-3333-4444-555555555555", Guid.NewGuid().ToString(), name: "Owner");

        // Somebody else's browser cannot complete a link requested by the owner.
        var wrongSession = await host.ReceiveAsync("microsoft", microsoft, member, intent);
        wrongSession.Location.ShouldBe("/account?error=link-session-mismatch");

        var linked = await host.ReceiveAsync("microsoft", microsoft, owner, intent);
        linked.Location.ShouldBe("/account");
        linked.SignedIn.ShouldBeFalse(); // the existing session stays; no new one is issued
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM \"AspNetUserLogins\" WHERE user_id = '{family.OwnerUserId}'")).ShouldBe(2);

        // The same identity cannot be linked to a second person, and a second login of the same provider is refused.
        (await member.PostAsync("/auth/link", new { provider = "microsoft" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var memberIntent = host.ConsumeIntent(member);
        (await host.ReceiveAsync("microsoft", microsoft, member, memberIntent)).Location.ShouldBe("/account?error=identity-in-use");
        (await owner.PostAsync("/auth/link", new { provider = "microsoft" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var another = AuthTestHost.MicrosoftClaims("11111111-2222-3333-4444-555555555555", Guid.NewGuid().ToString());
        (await host.ReceiveAsync("microsoft", another, owner, host.ConsumeIntent(owner))).Location.ShouldBe("/account?error=provider-already-linked");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AProviderCanBeUnlinked_ButNeverTheLastOne()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        await host.AddLoginAsync(family.OwnerUserId, "google", "g-owner");
        await host.AddLoginAsync(family.OwnerUserId, "microsoft", "tid:oid");
        var owner = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);

        (await owner.DeleteAsync("/api/account/logins/microsoft")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var last = await owner.DeleteAsync("/api/account/logins/google");

        last.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TestBrowser.ReadJsonAsync(last)).GetProperty("title").GetString().ShouldBe("last-provider");
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM \"AspNetUserLogins\" WHERE user_id = '{family.OwnerUserId}'")).ShouldBe(1);
        (await owner.DeleteAsync("/api/account/logins/github")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action IN ('provider.unlinked')")).ShouldBe(1);
    }
}
