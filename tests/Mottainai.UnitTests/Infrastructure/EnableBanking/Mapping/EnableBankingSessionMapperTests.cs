using System.Text.Json;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.EnableBanking.Mapping;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Mapping;

public class EnableBankingSessionMapperTests
{
    [Fact]
    public void SessionStatus_ReadsTheStateTheValidityAndTheAccounts()
    {
        using var document = JsonDocument.Parse("""
            {"status":"AUTHORIZED","access":{"valid_until":"2027-06-09T19:10:20.697541Z"},
             "accounts":["uid-1","uid-2"],"accounts_data":[{"uid":"uid-1","identification_hash":"H1"},{"uid":"uid-2","identification_hash":"H2"}]}
            """);

        var status = EnableBankingSessionMapper.MapSessionStatus(document.RootElement);

        status.State.ShouldBe(BankSessionState.Authorized);
        status.ProviderStatus.ShouldBe("AUTHORIZED");
        status.ValidUntil.ShouldBe(new DateTimeOffset(2027, 6, 9, 19, 10, 20, TimeSpan.Zero).AddTicks(6975410));
        status.Accounts.Select(a => (a.Uid, a.IdentificationHash)).ShouldBe([("uid-1", "H1"), ("uid-2", "H2")]);
    }

    [Theory]
    [InlineData("AUTHORIZED", BankSessionState.Authorized)]
    [InlineData("PENDING_AUTHORIZATION", BankSessionState.PendingAuthorization)]
    [InlineData("EXPIRED", BankSessionState.Expired)]
    [InlineData("REVOKED", BankSessionState.Revoked)]
    [InlineData("CLOSED", BankSessionState.Closed)]
    [InlineData("CANCELLED", BankSessionState.Cancelled)]
    [InlineData("INVALID", BankSessionState.Invalid)]
    [InlineData("RETURNED_FROM_BANK", BankSessionState.Other)]
    [InlineData("SOMETHING_NEW", BankSessionState.Other)]
    public void SessionStatus_MapsEveryDocumentedState(string status, BankSessionState expected)
    {
        using var document = JsonDocument.Parse($$"""{"status":"{{status}}"}""");

        var mapped = EnableBankingSessionMapper.MapSessionStatus(document.RootElement);

        mapped.State.ShouldBe(expected);
        mapped.ProviderStatus.ShouldBe(status);
    }

    [Fact]
    public void SessionStatus_WithoutAStatus_IsMalformed()
    {
        using var document = JsonDocument.Parse("{}");

        Should.Throw<FormatException>(() => EnableBankingSessionMapper.MapSessionStatus(document.RootElement));
    }

    [Fact]
    public void Aspsps_ReadTheConsentValidityTheTypesAndTheRequiredHeaders()
    {
        using var document = JsonDocument.Parse("""
            {"aspsps":[
              {"name":"Banco A","country":"ES","maximum_consent_validity":15552000,"psu_types":["personal","business"],"required_psu_headers":["Psu-Ip-Address"],"logo":"x"},
              {"name":"Banco B","country":"ES"}]}
            """);

        var banks = EnableBankingSessionMapper.MapAspsps(document.RootElement);

        banks[0].Ref.ShouldBe(new AspspRef("Banco A", "ES"));
        banks[0].MaximumConsentValidity.ShouldBe(TimeSpan.FromDays(180));
        banks[0].PsuTypes.ShouldBe(["personal", "business"]);
        banks[0].RequiredPsuHeaders.ShouldBe(["Psu-Ip-Address"]);
        banks[1].MaximumConsentValidity.ShouldBeNull();
        banks[1].PsuTypes.ShouldBeEmpty();
    }

    [Fact]
    public void Application_ReadsTheActiveFlagTheEnvironmentAndTheRedirects()
    {
        using var document = JsonDocument.Parse("""
            {"name":"x","active":true,"environment":"SANDBOX","redirect_urls":["https://localhost:7443/banking/callback"],"countries":["ES","FR"],"services":["AIS"]}
            """);

        var info = EnableBankingSessionMapper.MapApplication(document.RootElement);

        info.Active.ShouldBeTrue();
        info.Environment.ShouldBe("SANDBOX");
        info.RedirectUrls.ShouldBe(["https://localhost:7443/banking/callback"]);
        info.Countries.ShouldBe(["ES", "FR"]);
    }

    [Fact]
    public void Authorisation_NeedsTheUrlAndTheId()
    {
        using var ok = JsonDocument.Parse("""{"url":"https://bank/auth?x=1","authorization_id":"a-1","psu_id_hash":"h"}""");
        using var missing = JsonDocument.Parse("""{"authorization_id":"a-1"}""");

        EnableBankingSessionMapper.MapAuthorisation(ok.RootElement).AuthorizationId.ShouldBe("a-1");
        Should.Throw<FormatException>(() => EnableBankingSessionMapper.MapAuthorisation(missing.RootElement));
    }
}
