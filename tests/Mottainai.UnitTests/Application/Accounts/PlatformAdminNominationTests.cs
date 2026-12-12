using Mottainai.Web.Application.Accounts;

namespace Mottainai.UnitTests.Application.Accounts;

public class PlatformAdminNominationTests
{
    private static readonly string[] Nominated = ["owner@example.test"];
    private const string Personal = "9188040d-6c67-4c5b-b112-36a304b66dad";

    private static ExternalIdentity Google(string? email, bool verified) => new("google", "sub-1", email, verified, null, null);

    private static ExternalIdentity Microsoft(string? email, string tenant) => new("microsoft", $"{tenant}:oid", email, false, null, tenant);

    [Fact]
    public void Google_AVerifiedListedAddress_Nominates() => PlatformAdminNomination.IsNominated(Google("owner@example.test", true), Nominated).ShouldBeTrue();

    [Fact]
    public void Google_AnUnverifiedAddress_DoesNot() => PlatformAdminNomination.IsNominated(Google("owner@example.test", false), Nominated).ShouldBeFalse();

    [Fact]
    public void TheComparisonIgnoresCaseAndSurroundingSpaces() =>
        PlatformAdminNomination.IsNominated(Google(" Owner@Example.TEST ", true), [" owner@example.test"]).ShouldBeTrue();

    [Theory]
    [InlineData("someone@example.test")]
    [InlineData("owner@example.test.evil")]
    [InlineData("xowner@example.test")]
    [InlineData("")]
    [InlineData(null)]
    public void AnAddressThatIsNotListed_DoesNot(string? email) => PlatformAdminNomination.IsNominated(Google(email, true), Nominated).ShouldBeFalse();

    [Fact]
    public void Microsoft_APersonalAccount_Nominates() =>
        PlatformAdminNomination.IsNominated(Microsoft("owner@example.test", Personal), Nominated).ShouldBeTrue();

    [Fact]
    public void Microsoft_AWorkAccount_NeverNominates_BecauseATenantAdminCanSetAnyEmail() =>
        PlatformAdminNomination.IsNominated(Microsoft("owner@example.test", "11111111-2222-3333-4444-555555555555"), Nominated).ShouldBeFalse();

    [Fact]
    public void NoNominatedAddresses_NobodyIsNominated() => PlatformAdminNomination.IsNominated(Google("owner@example.test", true), []).ShouldBeFalse();

    [Fact]
    public void AnUnknownProvider_DoesNot() =>
        PlatformAdminNomination.IsNominated(new ExternalIdentity("github", "k", "owner@example.test", true, null, null), Nominated).ShouldBeFalse();
}
