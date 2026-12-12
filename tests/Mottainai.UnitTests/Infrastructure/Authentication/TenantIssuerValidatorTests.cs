using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.UnitTests.Infrastructure.Authentication;

public class TenantIssuerValidatorTests
{
    private const string Template = "https://login.microsoftonline.com/{tenantid}/v2.0";
    private const string TenantA = "11111111-2222-3333-4444-555555555555";
    private const string TenantB = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";

    [Fact]
    public void ValidTenant_IssuerMatchesTheTokensOwnTid() =>
        TenantIssuerValidator.IsValid($"https://login.microsoftonline.com/{TenantA}/v2.0", TenantA, [Template]).ShouldBeTrue();

    [Fact]
    public void WrongTid_ATokenCannotClaimAnotherTenantsIssuer() =>
        TenantIssuerValidator.IsValid($"https://login.microsoftonline.com/{TenantB}/v2.0", TenantA, [Template]).ShouldBeFalse();

    [Fact]
    public void PersonalAccount_UsesTheFixedConsumerTenant() =>
        TenantIssuerValidator.IsValid(
            "https://login.microsoftonline.com/9188040d-6c67-4c5b-b112-36a304b66dad/v2.0",
            "9188040d-6c67-4c5b-b112-36a304b66dad",
            [Template]).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("*")]
    [InlineData("11111111-2222-3333-4444-5555555555555")]
    public void MissingOrMalformedTid_IsRejected(string? tid) =>
        TenantIssuerValidator.IsValid($"https://login.microsoftonline.com/{tid}/v2.0", tid, [Template]).ShouldBeFalse();

    [Fact]
    public void TheTemplateItselfIsNeverAValidIssuer() =>
        TenantIssuerValidator.IsValid(Template, TenantA, [Template]).ShouldBeFalse();

    [Fact]
    public void AnIssuerOfAnotherHost_IsRejected() =>
        TenantIssuerValidator.IsValid($"https://evil.example/{TenantA}/v2.0", TenantA, [Template]).ShouldBeFalse();

    [Fact]
    public void NoConfiguredIssuer_FailsClosed()
    {
        TenantIssuerValidator.IsValid($"https://login.microsoftonline.com/{TenantA}/v2.0", TenantA, []).ShouldBeFalse();
        TenantIssuerValidator.IsValid(null, TenantA, [Template]).ShouldBeFalse();
    }

    [Fact]
    public void AnIssuerWithoutTheTemplate_IsComparedExactly()
    {
        TenantIssuerValidator.IsValid("https://accounts.google.com", null, ["https://accounts.google.com"]).ShouldBeTrue();
        TenantIssuerValidator.IsValid("https://accounts.google.com/", null, ["https://accounts.google.com"]).ShouldBeFalse();
        TenantIssuerValidator.IsValid("http://localhost:8080/google", null, ["http://localhost:8080/google"]).ShouldBeTrue();
    }
}
