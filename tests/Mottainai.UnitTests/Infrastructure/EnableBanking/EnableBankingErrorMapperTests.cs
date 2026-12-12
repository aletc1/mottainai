using System.Net;
using System.Text;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

public class EnableBankingErrorMapperTests
{
    [Theory]
    [InlineData("EXPIRED_SESSION", 401, typeof(SessionExpiredException))]
    [InlineData("REVOKED_SESSION", 401, typeof(SessionRevokedException))]
    [InlineData("CLOSED_SESSION", 400, typeof(SessionRevokedException))]
    [InlineData("SESSION_DOES_NOT_EXIST", 404, typeof(ConsentInvalidException))]
    [InlineData("WRONG_SESSION_STATUS", 400, typeof(ConsentInvalidException))]
    [InlineData("ACCESS_DENIED", 403, typeof(ConsentInvalidException))]
    [InlineData("ASPSP_ACCOUNT_NOT_ACCESSIBLE", 403, typeof(ConsentInvalidException))]
    [InlineData("ACCOUNT_DOES_NOT_EXIST", 404, typeof(ConsentInvalidException))]
    [InlineData("EXPIRED_AUTHORIZATION_CODE", 422, typeof(ConsentInvalidException))]
    [InlineData("WRONG_AUTHORIZATION_CODE", 422, typeof(ConsentInvalidException))]
    [InlineData("ASPSP_RATE_LIMIT_EXCEEDED", 429, typeof(AspspRateLimitedException))]
    [InlineData("ASPSP_ERROR", 500, typeof(AspspUnavailableException))]
    [InlineData("ASPSP_TIMEOUT", 408, typeof(AspspUnavailableException))]
    [InlineData("UNAUTHORIZED_ACCESS", 401, typeof(ConnectorMisconfiguredException))]
    [InlineData("REDIRECT_URI_NOT_ALLOWED", 422, typeof(ConnectorMisconfiguredException))]
    [InlineData("PSU_HEADER_NOT_PROVIDED", 422, typeof(PsuHeadersRejectedException))]
    [InlineData("PSU_HEADER_INVALID", 422, typeof(PsuHeadersRejectedException))]
    [InlineData("WRONG_TRANSACTIONS_PERIOD", 422, typeof(TransactionsPeriodRejectedException))]
    [InlineData("WRONG_DATE_INTERVAL", 422, typeof(TransactionsPeriodRejectedException))]
    [InlineData("DATE_FROM_IN_FUTURE", 422, typeof(TransactionsPeriodRejectedException))]
    [InlineData("WRONG_REQUEST_PARAMETERS", 422, typeof(ProviderErrorException))]
    [InlineData("WRONG_CONTINUATION_KEY", 422, typeof(ProviderErrorException))]
    [InlineData("SOMETHING_NEW", 400, typeof(ProviderErrorException))]
    [InlineData("SOMETHING_NEW", 502, typeof(AspspUnavailableException))]
    [InlineData("INTERNAL_ERROR", 500, typeof(AspspUnavailableException))]
    [InlineData("SOMETHING_NEW", 408, typeof(AspspUnavailableException))]
    public void Map_ByErrorCode(string code, int status, Type expected)
    {
        var exception = Map(status, $$"""{"error":"{{code}}","message":"text","code":{{status}}}""");

        exception.GetType().ShouldBe(expected);
        exception.Details.ProviderErrorCode.ShouldBe(code);
        exception.Details.HttpStatus.ShouldBe(status);
    }

    [Theory]
    [InlineData(401, """{"code":401,"message":"Wrong signature"}""", typeof(ConnectorMisconfiguredException))] // observed in the spike
    [InlineData(403, """{"message":"Forbidden"}""", typeof(ConnectorMisconfiguredException))] // observed: wrong application id
    [InlineData(429, "{}", typeof(AspspRateLimitedException))]
    [InlineData(408, "{}", typeof(AspspUnavailableException))]
    [InlineData(500, "", typeof(AspspUnavailableException))]
    [InlineData(503, "<html>", typeof(AspspUnavailableException))]
    [InlineData(404, "{}", typeof(ProviderErrorException))]
    [InlineData(422, "null", typeof(ProviderErrorException))]
    public void Map_WithoutAnErrorCode_UsesTheStatus(int status, string body, Type expected)
    {
        var exception = Map(status, body);

        exception.GetType().ShouldBe(expected);
        exception.Details.ProviderErrorCode.ShouldBeNull();
    }

    [Fact]
    public void Map_AnUnknownCodeOnA429_IsStillRateLimited() =>
        Map(429, """{"error":"SOMETHING_NEW"}""").ShouldBeOfType<AspspRateLimitedException>();

    [Fact]
    public void Map_CarriesTheRetryAfterAndTheRequestId()
    {
        var exception = EnableBankingErrorMapper.Map("balances", new AspspRef("Bank", "ES"), HttpStatusCode.TooManyRequests,
            """{"error":"ASPSP_RATE_LIMIT_EXCEEDED"}"""u8, "req-7", TimeSpan.FromMinutes(5));

        var limited = exception.ShouldBeOfType<AspspRateLimitedException>();
        limited.RetryAfter.ShouldBe(TimeSpan.FromMinutes(5));
        limited.Details.ProviderRequestId.ShouldBe("req-7");
        limited.Details.Aspsp.ShouldBe(new AspspRef("Bank", "ES"));
    }

    [Fact]
    public void Map_NeverCopiesTheResponseTextIntoTheException()
    {
        var exception = Map(422, """{"error":"WRONG_REQUEST_PARAMETERS","message":"Account ES9121000418450200051332 of Maria","detail":{"x":"Maria"}}""");

        exception.ToString().ShouldNotContain("Maria");
        exception.ToString().ShouldNotContain("ES91");
    }

    private static BankProviderException Map(int status, string body) =>
        EnableBankingErrorMapper.Map("transactions", null, (HttpStatusCode)status, Encoding.UTF8.GetBytes(body), null, null);
}
