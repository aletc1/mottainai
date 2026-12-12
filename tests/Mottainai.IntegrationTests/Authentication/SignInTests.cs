using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Authentication;

[Collection(PostgresCollectionDefinition.Name)]
public class SignInTests(PostgresFixture postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUninvitedIdentity_IsRejectedWithAFriendlyRedirect_AndNoUserIsCreated()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var browser = host.NewBrowser();

        var result = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-stranger", "stranger@example.test"), browser);

        result.SignedIn.ShouldBeFalse();
        result.Location.ShouldBe("/login?error=not-invited");
        browser.HasSession.ShouldBeFalse();
        (await host.UsersAsync()).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AKnownIdentity_SignsIn_AndTheSessionCookieCarriesNoTokensOrClaims()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        await host.AddLoginAsync(family.OwnerUserId, "google", "g-owner");
        var browser = host.NewBrowser();

        var result = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-owner", "owner@example.test", name: "Owner"), browser);

        result.SignedIn.ShouldBeTrue();
        result.Location.ShouldBe("/");
        var cookie = result.SetCookies.Single(c => c.StartsWith("__Host-mottainai=", StringComparison.Ordinal)).ToLowerInvariant();
        cookie.ShouldContain("secure");
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("samesite=lax");
        cookie.ShouldContain("path=/");
        cookie.ShouldNotContain("domain=");

        var me = await browser.GetAsync("/auth/me");
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await TestBrowser.ReadJsonAsync(me);
        json.EnumerateObject().Select(p => p.Name).Order().ShouldBe(["platformAdmin", "providers", "role", "tenant", "user"]);
        json.GetProperty("role").GetString().ShouldBe("Owner");
        json.GetProperty("platformAdmin").GetBoolean().ShouldBeFalse();
        (await me.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("token", Case.Insensitive);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameVerifiedEmailOnAnotherIdentity_IsNeverLinkedToTheExistingAccount()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        await host.AddLoginAsync(family.OwnerUserId, "google", "g-owner");
        var attacker = host.NewBrowser();

        // Same address the owner uses, verified by the provider, but a different identity key (sub): this is the "nOAuth" scenario.
        var result = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-attacker", "owner@example.test"), attacker);

        result.SignedIn.ShouldBeFalse();
        attacker.HasSession.ShouldBeFalse();
        (await host.CountAsync(db => db.UserLogins)).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APlatformAdminIsPromotedOnlyByAVerifiedNominatedEmail_AndOnlyWhileNoAdminExists()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var unverified = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-1", AuthTestHost.AdminEmail, verified: false), host.NewBrowser());
        var workAccount = await host.ReceiveAsync("microsoft", AuthTestHost.MicrosoftClaims("11111111-2222-3333-4444-555555555555", Guid.NewGuid().ToString(), AuthTestHost.AdminEmail), host.NewBrowser());
        unverified.SignedIn.ShouldBeFalse();
        workAccount.SignedIn.ShouldBeFalse();
        (await host.UsersAsync()).ShouldBe(0);

        var browser = host.NewBrowser();
        var admin = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-admin", AuthTestHost.AdminEmail), browser);
        admin.SignedIn.ShouldBeTrue();
        (await host.CountAsync(db => db.PlatformAdmins)).ShouldBe(1);

        // Once an administrator exists the e-mail can never mint another, even from a verified account with the same address.
        var second = await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-second", AuthTestHost.AdminEmail), host.NewBrowser());
        second.SignedIn.ShouldBeFalse();
        (await host.UsersAsync()).ShouldBe(1);

        var me = await TestBrowser.ReadJsonAsync(await browser.GetAsync("/auth/me"));
        me.GetProperty("platformAdmin").GetBoolean().ShouldBeTrue();
        me.GetProperty("tenant").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APersonalMicrosoftAccount_CanBeNominated()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var result = await host.ReceiveAsync("microsoft", AuthTestHost.MicrosoftClaims("9188040d-6c67-4c5b-b112-36a304b66dad", Guid.NewGuid().ToString(), AuthTestHost.AdminEmail), host.NewBrowser());

        result.SignedIn.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnIdTokenWithoutAStableKey_IsRefused()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        var result = await host.ReceiveAsync("google", [new System.Security.Claims.Claim("email", AuthTestHost.AdminEmail), new System.Security.Claims.Claim("email_verified", "true")], host.NewBrowser());

        result.SignedIn.ShouldBeFalse();
        result.Location.ShouldBe("/login?error=provider-error");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ThePreTenantLookups_UseADbContextOfTheirOwn_AndLeaveNoScopeBehind()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");

        using var scope = host.Factory.Services.CreateScope();
        var handlerDb = scope.ServiceProvider.GetRequiredService<Mottainai.Web.Infrastructure.Persistence.MottainaiDbContext>();
        var lookups = scope.ServiceProvider.GetRequiredService<Mottainai.Web.Application.Accounts.IPreTenantLookups>();
        var tenancy = scope.ServiceProvider.GetRequiredService<Mottainai.Web.Application.Tenancy.ITenantContext>();

        var membership = await lookups.FindMembershipAsync(family.OwnerUserId, TestContext.Current.CancellationToken);

        membership.ShouldNotBeNull();
        membership.TenantId.ShouldBe(family.TenantId);
        handlerDb.ChangeTracker.Entries().ShouldBeEmpty(); // nothing from another tenant ever entered the caller's context
        tenancy.IsSystem.ShouldBeFalse();
        tenancy.TenantId.ShouldBeNull();
    }
}
