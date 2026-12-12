using System.Net;
using System.Text.Json;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Authentication;

[Collection(PostgresCollectionDefinition.Name)]
public class MembersTests(PostgresFixture postgres)
{
    private static string TokenOf(JsonElement created) => created.GetProperty("link").GetString()![(created.GetProperty("link").GetString()!.IndexOf('#', StringComparison.Ordinal) + 1)..];

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnOwnerOfAnotherFamily_CannotSeeChangeOrRemoveThisFamilysMembers()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var a = await TenantTestData.CreateFamilyAsync(host.Database, "family-a");
        var b = await TenantTestData.CreateFamilyAsync(host.Database, "family-b");
        var ownerB = host.NewBrowser();
        await host.OpenSessionAsync(ownerB, b.OwnerUserId, b.TenantId);

        var list = await TestBrowser.ReadJsonAsync(await ownerB.GetAsync("/api/members"));
        list.EnumerateArray().Select(m => m.GetProperty("userId").GetGuid()).Order().ShouldBe(new[] { b.OwnerUserId, b.MemberUserId }.Order());

        (await ownerB.PutAsync($"/api/members/{a.MemberUserId}/role", new { role = "Owner" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ownerB.DeleteAsync($"/api/members/{a.MemberUserId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM tenant_members WHERE tenant_id = '{a.TenantId}'")).ShouldBe(2);
        (await host.Database.ScalarAsync<string>($"SELECT role FROM tenant_members WHERE user_id = '{a.MemberUserId}'")).ShouldBe("Member");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RemovingAMember_RevokesTheirSessionAtOnce_AndDeletesThem_WhenNothingReferencesThem()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);

        // A member who joined by invitation holds no account share and owns no connector.
        var token = TokenOf(await TestBrowser.ReadJsonAsync(await owner.PostAsync("/api/invitations", new { role = "Member", emailHint = (string?)null })));
        var wife = host.NewBrowser();
        await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-wife"), wife, "invite|" + token);
        (await wife.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var wifeId = await host.Database.ScalarAsync<Guid>("SELECT user_id FROM \"AspNetUserLogins\" WHERE provider_key = 'g-wife'");

        (await owner.DeleteAsync($"/api/members/{wifeId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Her very next request is refused, without waiting for any expiry.
        (await wife.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await wife.GetAsync("/api/members")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.SessionsOfAsync(wifeId)).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM \"AspNetUsers\" WHERE id = '{wifeId}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM tenant_members WHERE user_id = '{wifeId}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'member.removed'")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RemovingAMember_WhoLeftAnAbandonedBankAuthorisation_StillWorks_AndTakesItWithThem()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);
        var token = TokenOf(await TestBrowser.ReadJsonAsync(await owner.PostAsync("/api/invitations", new { role = "Member", emailHint = (string?)null })));
        var wife = host.NewBrowser();
        await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-wife"), wife, "invite|" + token);
        var wifeId = await host.Database.ScalarAsync<Guid>("SELECT user_id FROM \"AspNetUserLogins\" WHERE provider_key = 'g-wife'");

        // She started connecting a bank and never came back: a consumed one-time authorisation of hers is all that is left.
        await host.Database.ExecuteAsync($"INSERT INTO bank_authorisations (id, tenant_id, user_id, eb_application_id, aspsp_name, aspsp_country, psu_type, valid_until, state_hash, created_at, expires_at) SELECT gen_random_uuid(), tenant_id, '{wifeId}', id, 'Mock ASPSP', 'ES', 'personal', now() + interval '1 day', decode(md5(random()::text), 'hex'), now(), now() + interval '15 minutes' FROM eb_applications WHERE tenant_id = '{family.TenantId}' LIMIT 1");

        (await owner.DeleteAsync($"/api/members/{wifeId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM bank_authorisations WHERE user_id = '{wifeId}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM tenant_members WHERE user_id = '{wifeId}'")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RemovingAMemberWhoStillHoldsAnAccountShare_Is409_ButTheirAccessIsRevokedAnyway()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam"); // the member holds half of the joint account
        await host.AddLoginAsync(family.MemberUserId, "google", "g-member");
        var owner = host.NewBrowser();
        var member = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);
        await host.OpenSessionAsync(member, family.MemberUserId, family.TenantId);

        var response = await owner.DeleteAsync($"/api/members/{family.MemberUserId}");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TestBrowser.ReadJsonAsync(response)).GetProperty("title").GetString().ShouldBe("member-in-use");
        (await member.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.SessionsOfAsync(family.MemberUserId)).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM \"AspNetUserLogins\" WHERE user_id = '{family.MemberUserId}'")).ShouldBe(0);
        // Their rows stay, so the joint account's shares still add up.
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM bank_account_holders WHERE user_id = '{family.MemberUserId}'")).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnOwner_CannotRemoveThemselves_NorDemoteOrRemoveTheLastOwner()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);

        (await owner.DeleteAsync($"/api/members/{family.OwnerUserId}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var demote = await owner.PutAsync($"/api/members/{family.OwnerUserId}/role", new { role = "Member" });
        demote.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TestBrowser.ReadJsonAsync(demote)).GetProperty("title").GetString().ShouldBe("last-owner");

        // With a second owner the first may step down.
        (await owner.PutAsync($"/api/members/{family.MemberUserId}/role", new { role = "Owner" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await owner.PutAsync($"/api/members/{family.OwnerUserId}/role", new { role = "Member" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action = 'member.role_changed'")).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMember_CanListButNotManageMembers()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var member = host.NewBrowser();
        await host.OpenSessionAsync(member, family.MemberUserId, family.TenantId);

        (await member.GetAsync("/api/members")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await member.PutAsync($"/api/members/{family.OwnerUserId}/role", new { role = "Member" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.DeleteAsync($"/api/members/{family.OwnerUserId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARoleChangeIsFeltAtOnce_BecauseTheRoleIsReadFromTheDatabaseEveryTime()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = host.NewBrowser();
        var member = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);
        await host.OpenSessionAsync(member, family.MemberUserId, family.TenantId);
        (await member.GetAsync("/api/invitations")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await owner.PutAsync($"/api/members/{family.MemberUserId}/role", new { role = "Owner" });

        (await member.GetAsync("/api/invitations")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APlatformAdminWhoOwnsAFamily_CannotBeDestroyedByAnotherOwner()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var admin = host.NewBrowser();
        await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-admin", AuthTestHost.AdminEmail), admin);
        (await admin.PostAsync("/api/admin/tenants", new { name = "Casa", owner = "Me" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        var created = await TestBrowser.ReadJsonAsync(await admin.PostAsync("/api/invitations", new { role = "Owner", emailHint = (string?)null }));
        var second = host.NewBrowser();
        await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-second"), second, "invite|" + TokenOf(created));
        var adminId = await host.Database.ScalarAsync<Guid>("SELECT user_id FROM platform_admins");

        (await second.DeleteAsync($"/api/members/{adminId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // The family membership and the sessions are gone; the global account, its login and the administrator grant are not.
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM tenant_members WHERE user_id = '{adminId}'")).ShouldBe(0);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM \"AspNetUsers\" WHERE id = '{adminId}'")).ShouldBe(1);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM \"AspNetUserLogins\" WHERE user_id = '{adminId}'")).ShouldBe(1);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM platform_admins")).ShouldBe(1);
        (await admin.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APlatformAdminWhoCannotBeRemoved_KeepsEverything_SoNothingPretendsToBeRevoked()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam"); // the member holds half of the joint account
        await host.Database.ExecuteAsync($"INSERT INTO platform_admins (user_id, granted_at) VALUES ('{family.MemberUserId}', now())");
        await host.AddLoginAsync(family.MemberUserId, "google", "g-admin-member");
        var owner = host.NewBrowser();
        var adminMember = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);
        await host.OpenSessionAsync(adminMember, family.MemberUserId, family.TenantId);

        (await owner.DeleteAsync($"/api/members/{family.MemberUserId}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await adminMember.GetAsync("/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM \"AspNetUserLogins\" WHERE user_id = '{family.MemberUserId}'")).ShouldBe(1);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM tenant_members WHERE user_id = '{family.MemberUserId}'")).ShouldBe(1);
    }
}
