using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.UnitTests.Application.Banking;

public class BankProviderExceptionTests
{
    [Fact]
    public void Message_HasOnlyTechnicalFields()
    {
        var details = new BankErrorDetails("transactions", 422, "PSU_HEADER_NOT_PROVIDED", "req-1", new AspspRef("Some Bank", "ES"));

        var exception = new PsuHeadersRejectedException(details);

        exception.Message.ShouldBe("Bank provider call 'transactions' failed: status=422 code=PSU_HEADER_NOT_PROVIDED reason=- request=req-1");
        exception.Details.ShouldBe(details);
    }

    [Fact]
    public void RateLimited_CarriesRetryAfter()
    {
        var exception = new AspspRateLimitedException(new BankErrorDetails("balances", 429), TimeSpan.FromSeconds(30));

        exception.RetryAfter.ShouldBe(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Dtos_DoNotPrintTheirContents()
    {
        new PsuContext("203.0.113.9", "agent").ToString().ShouldBe("PsuContext");
        new AuthorisationStarted("https://bank/one-time", "id").ToString().ShouldNotContain("one-time");
    }
}
