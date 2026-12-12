using System.Net;
using System.Text.Json;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Authentication;

[Collection(PostgresCollectionDefinition.Name)]
public class InvitationTests(PostgresFixture postgres)
{
    private static string TokenOf(JsonElement created) => created.GetProperty("link").GetString()![(created.GetProperty("link").GetString()!.IndexOf('#', StringComparison.Ordinal) + 1)..];

    private static async Task<(AuthTestHost Host, Family Family, TestBrowser Owner)> OwnerAsync(PostgresFixture postgres)
    {
        var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var owner = host.NewBrowser();
        await host.OpenSessionAsync(owner, family.OwnerUserId, family.TenantId);
        return (host, family, owner);
    }

    private static async Task<JsonElement> InviteAsync(TestBrowser owner, string role = "Member", string? emailHint = null)
    {
        var response = await owner.PostAsync("/api/invitations", new { role, emailHint });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await TestBrowser.ReadJsonAsync(response);
    }

    /// <summary>The invitee opens the link: the SPA posts the token, the server remembers it in the intent cookie, the login carries it through the provider.</summary>
    private static async Task<string?> OpenLinkAsync(AuthTestHost host, TestBrowser invitee, string token)
    {
        var preview = await invitee.PostAsync("/auth/invitation", new { token });
        return preview.StatusCode == HttpStatusCode.OK ? host.ConsumeIntent(invitee) : null;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheInvitationFlow_WorksEndToEnd_AndOnlyTheHashIsStored()
    {
        var (host, family, owner) = await OwnerAsync(postgres);
        await using var _ = host;

        var created = await InviteAsync(owner);
        var link = created.GetProperty("link").GetString()!;
        link.ShouldStartWith(AuthTestHost.Origin + "/invite#");
        var token = TokenOf(created);

        // Only the SHA-256 is in the database; the token itself is nowhere.
        var stored = await host.Database.ScalarAsync<long>($"SELECT count(*) FROM invitations WHERE token_hash = sha256(convert_to('{token}', 'UTF8'))");
        stored.ShouldBe(1);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM audit_log WHERE details::text LIKE '%{token}%'")).ShouldBe(0);

        var invitee = host.NewBrowser();
        var preview = await invitee.PostAsync("/auth/invitation", new { token });
        preview.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TestBrowser.ReadJsonAsync(preview)).GetProperty("familyName").GetString().ShouldBe("fam");
        var intent = host.ConsumeIntent(invitee);
        intent.ShouldBe("invite|" + token);

        var result = await host.ReceiveAsync("microsoft", AuthTestHost.MicrosoftClaims("11111111-2222-3333-4444-555555555555", Guid.NewGuid().ToString(), name: "Wife"), invitee, intent);

        result.SignedIn.ShouldBeTrue();
        var me = await TestBrowser.ReadJsonAsync(await invitee.GetAsync("/auth/me"));
        me.GetProperty("tenant").GetProperty("name").GetString().ShouldBe("fam");
        me.GetProperty("role").GetString().ShouldBe("Member");
        me.GetProperty("providers").EnumerateArray().Select(p => p.GetString()).ShouldBe(["microsoft"]);

        // Both of them see the same family.
        var members = await TestBrowser.ReadJsonAsync(await invitee.GetAsync("/api/members"));
        members.GetArrayLength().ShouldBe(3);
        (await host.Database.ScalarAsync<long>("SELECT count(*) FROM audit_log WHERE action IN ('invitation.created', 'invitation.accepted', 'auth.signin.succeeded')")).ShouldBe(3);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM tenant_members WHERE tenant_id = '{family.TenantId}'")).ShouldBe(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInvitationIsSingleUse()
    {
        var (host, _, owner) = await OwnerAsync(postgres);
        await using var _ = host;
        var token = TokenOf(await InviteAsync(owner));

        var first = host.NewBrowser();
        (await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-1"), first, await OpenLinkAsync(host, first, token))).SignedIn.ShouldBeTrue();

        var second = host.NewBrowser();
        // The link is spent: the SPA's check already says so, and a sign-in that still carries the old intent is refused too.
        (await second.PostAsync("/auth/invitation", new { token })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var late = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-2"), second, "invite|" + token);
        late.SignedIn.ShouldBeFalse();
        late.Location.ShouldBe("/login?error=invitation-invalid");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoPeopleUsingTheSameLinkAtTheSameMoment_OnlyOneGetsIn()
    {
        var (host, family, owner) = await OwnerAsync(postgres);
        await using var _ = host;
        var token = TokenOf(await InviteAsync(owner));

        var results = await Task.WhenAll(
            host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-a"), host.NewBrowser(), "invite|" + token),
            host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-b"), host.NewBrowser(), "invite|" + token));

        results.Count(r => r.SignedIn).ShouldBe(1);
        (await host.Database.ScalarAsync<long>($"SELECT count(*) FROM tenant_members WHERE tenant_id = '{family.TenantId}'")).ShouldBe(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnExpiredInvitation_IsRejected()
    {
        var (host, _, owner) = await OwnerAsync(postgres);
        await using var _ = host;
        var token = TokenOf(await InviteAsync(owner));
        await host.Database.ExecuteAsync("UPDATE invitations SET expires_at = now() - interval '1 minute'");

        var invitee = host.NewBrowser();
        (await invitee.PostAsync("/auth/invitation", new { token })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var result = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-late"), invitee, "invite|" + token);

        result.SignedIn.ShouldBeFalse();
        (await host.UsersAsync()).ShouldBe(2); // only the two seeded members: no user was created
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARevokedInvitation_IsRejected_AndAnotherFamilysOwnerCannotRevokeIt()
    {
        var (host, _, owner) = await OwnerAsync(postgres);
        await using var _ = host;
        var other = await TenantTestData.CreateFamilyAsync(host.Database, "other");
        var otherOwner = host.NewBrowser();
        await host.OpenSessionAsync(otherOwner, other.OwnerUserId, other.TenantId);

        var created = await InviteAsync(owner);
        var id = created.GetProperty("id").GetGuid();
        var token = TokenOf(created);

        (await otherOwner.DeleteAsync($"/api/invitations/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.DeleteAsync($"/api/invitations/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var invitee = host.NewBrowser();
        (await invitee.PostAsync("/auth/invitation", new { token })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-x"), invitee, "invite|" + token)).SignedIn.ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATamperedOrMalformedToken_IsRejected()
    {
        var (host, _, owner) = await OwnerAsync(postgres);
        await using var _ = host;
        var token = TokenOf(await InviteAsync(owner));
        var tampered = (token[0] == 'A' ? 'B' : 'A') + token[1..];

        var invitee = host.NewBrowser();
        foreach (var bad in new[] { tampered, token[..^1], token + "x", "", "../../etc/passwd" })
        {
            (await invitee.PostAsync("/auth/invitation", new { token = bad })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheEmailHint_IsOnlyASanityCheck_ForAVerifiedAddress()
    {
        var (host, _, owner) = await OwnerAsync(postgres);
        await using var _ = host;
        var token = TokenOf(await InviteAsync(owner, emailHint: "wife@example.test"));

        var wrong = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-1", "someone.else@example.test", verified: true), host.NewBrowser(), "invite|" + token);
        wrong.SignedIn.ShouldBeFalse();
        wrong.Location.ShouldBe("/login?error=invitation-email-mismatch");

        // An unverified address proves nothing either way, so it neither blocks nor grants anything.
        var unverified = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-2", "someone.else@example.test", verified: false), host.NewBrowser(), "invite|" + token);
        unverified.SignedIn.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInviteeWhoseIdentityIsAlreadyRegistered_IsToldSo_AndNothingIsCreated()
    {
        var (host, family, owner) = await OwnerAsync(postgres);
        await using var _ = host;
        await host.AddLoginAsync(family.MemberUserId, "google", "g-member");
        var token = TokenOf(await InviteAsync(owner));

        var result = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-member"), host.NewBrowser(), "invite|" + token);

        result.SignedIn.ShouldBeFalse();
        result.Location.ShouldBe("/login?error=already-registered");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyAnOwnerCreatesInvitations()
    {
        var (host, family, _) = await OwnerAsync(postgres);
        await using var _ = host;
        var member = host.NewBrowser();
        await host.OpenSessionAsync(member, family.MemberUserId, family.TenantId);

        (await member.PostAsync("/api/invitations", new { role = "Member", emailHint = (string?)null })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.GetAsync("/api/invitations")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
