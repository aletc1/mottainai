using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

public sealed class EnableBankingClientTests : IDisposable
{
    private readonly TestKeys _keys = new();

    public void Dispose() => _keys.Dispose();

    [Fact]
    public async Task GetTransactions_SendsTheBearerTokenAndTheQuery()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"transactions":[],"continuation_key":null}""");
        var client = TestClients.Create(handler, _keys);
        var query = new TransactionsRequest(new DateOnly(2025, 1, 31), null, TransactionsStrategy.Longest, BankTransactionStatusFilter.Booked, "key 1");

        await client.GetTransactionsAsync(TestClients.Call, "uid-1", query, TestContext.Current.CancellationToken);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.RequestUri!.PathAndQuery.ShouldBe(
            "/accounts/uid-1/transactions?date_from=2025-01-31&strategy=longest&transaction_status=BOOK&continuation_key=key%201");
        request.Headers.Authorization!.Scheme.ShouldBe("Bearer");
        request.Headers.Authorization.Parameter!.Split('.').Length.ShouldBe(3);
        request.Headers.Contains("Psu-Ip-Address").ShouldBeFalse();
    }

    [Fact]
    public async Task GetTransactions_WithTheDefaultStrategy_OmitsIt()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"transactions":[]}""");
        var client = TestClients.Create(handler, _keys);

        await client.GetTransactionsAsync(TestClients.Call, "uid-1", new TransactionsRequest(Status: BankTransactionStatusFilter.Pending), TestContext.Current.CancellationToken);

        handler.Requests.ShouldHaveSingleItem().RequestUri!.PathAndQuery.ShouldBe("/accounts/uid-1/transactions?transaction_status=PDNG");
    }

    [Fact]
    public async Task GetBalances_SendsAllThePsuHeadersGiven()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"balances":[]}""");
        var client = TestClients.Create(handler, _keys);
        var psu = new PsuContext("203.0.113.9", "agent", Referer: "https://app", Accept: "*/*", AcceptCharset: "utf-8", AcceptEncoding: "gzip", AcceptLanguage: "es", GeoLocation: "-1.2,6.7");

        await client.GetBalancesAsync(TestClients.Call with { Psu = psu }, "uid-1", TestContext.Current.CancellationToken);

        var headers = handler.Requests.ShouldHaveSingleItem().Headers;
        headers.GetValues("Psu-Ip-Address").ShouldHaveSingleItem().ShouldBe("203.0.113.9");
        headers.GetValues("Psu-User-Agent").ShouldHaveSingleItem().ShouldBe("agent");
        headers.GetValues("Psu-Referer").ShouldHaveSingleItem().ShouldBe("https://app");
        headers.GetValues("Psu-Accept").ShouldHaveSingleItem().ShouldBe("*/*");
        headers.GetValues("Psu-Accept-Charset").ShouldHaveSingleItem().ShouldBe("utf-8");
        headers.GetValues("Psu-Accept-Encoding").ShouldHaveSingleItem().ShouldBe("gzip");
        headers.GetValues("Psu-Accept-Language").ShouldHaveSingleItem().ShouldBe("es");
        headers.GetValues("Psu-Geo-Location").ShouldHaveSingleItem().ShouldBe("-1.2,6.7");
    }

    [Fact]
    public async Task PsuHeaders_AreOnlySentToTheEndpointsThatTakeThem()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{}""");
        var client = TestClients.Create(handler, _keys);
        var context = TestClients.Call with { Psu = new PsuContext("203.0.113.9", "agent") };

        await client.GetSessionAsync(context, "s-1", TestContext.Current.CancellationToken);
        await client.CreateSessionAsync(context, "code", TestContext.Current.CancellationToken);
        await client.DeleteSessionAsync(context, "s-1", TestContext.Current.CancellationToken);

        handler.Requests.Select(r => r.Headers.Contains("Psu-Ip-Address")).ShouldBe([false, false, true]);
        handler.Requests.Select(r => r.Method.Method).ShouldBe(["GET", "POST", "DELETE"]);
    }

    [Fact]
    public async Task Request_WhenTheApiFails_ThrowsWithTechnicalFieldsOnly()
    {
        var handler = new StubHandler(HttpStatusCode.UnprocessableEntity,
            """{"message":"secret bank text for ES0000000000000000000000","code":422,"error":"PSU_HEADER_NOT_PROVIDED"}""");
        var client = TestClients.Create(handler, _keys);

        var exception = await Should.ThrowAsync<PsuHeadersRejectedException>(
            () => client.GetBalancesAsync(TestClients.Call, "uid-1", TestContext.Current.CancellationToken));

        exception.Details.ShouldBe(new BankErrorDetails("balances", 422, "PSU_HEADER_NOT_PROVIDED", null, TestClients.Call.Aspsp));
        exception.ToString().ShouldNotContain("secret");
    }

    [Fact]
    public async Task Request_WhenTheErrorBodyIsNotJson_FallsBackToTheStatus()
    {
        var client = TestClients.Create(new StubHandler(HttpStatusCode.BadGateway, "<html>bad gateway</html>"), _keys);

        var exception = await Should.ThrowAsync<AspspUnavailableException>(
            () => client.GetApplicationAsync(TestClients.Connector, TestContext.Current.CancellationToken));

        exception.Details.HttpStatus.ShouldBe(502);
        exception.Details.ProviderErrorCode.ShouldBeNull();
    }

    [Fact]
    public async Task Request_WhenTheTransportFails_IsAnUnavailableBank()
    {
        var client = TestClients.Create(new ThrowingHandler(new HttpRequestException("name resolution failed")), _keys);

        var exception = await Should.ThrowAsync<AspspUnavailableException>(
            () => client.GetBalancesAsync(TestClients.Call, "uid-1", TestContext.Current.CancellationToken));

        exception.Reason.ShouldBe("TRANSPORT:HttpRequestException");
    }

    [Fact]
    public async Task Request_WhenTheCallerCancels_StaysACancellation()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var client = TestClients.Create(new ThrowingHandler(new OperationCanceledException(source.Token)), _keys);

        await Should.ThrowAsync<OperationCanceledException>(() => client.GetBalancesAsync(TestClients.Call, "uid-1", source.Token));
    }

    [Fact]
    public async Task Request_WithoutASigningKey_IsAMisconfiguredConnector()
    {
        var client = TestClients.Create(new StubHandler(HttpStatusCode.OK, "{}"), _keys);

        await Should.ThrowAsync<ConnectorMisconfiguredException>(
            () => client.GetApplicationAsync(new BankConnector("app-id-1", "unknown-key"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateSession_WhenTheApiFails_IsNeverRetried()
    {
        // The real pipeline (ServiceDefaults + AddEnableBanking): a retried POST would reuse the single-use code.
        var handler = new StubHandler(HttpStatusCode.ServiceUnavailable, "{}");
        using var host = BuildHost(handler);
        var client = host.Services.GetRequiredService<EnableBankingClient>();

        await Should.ThrowAsync<AspspUnavailableException>(
            () => client.CreateSessionAsync(TestClients.Call, "code", TestContext.Current.CancellationToken));

        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GetBalances_WhenTheBankFailsOnce_IsRetriedAndSucceeds()
    {
        var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        using var host = BuildHost(handler);
        var client = host.Services.GetRequiredService<EnableBankingClient>();

        var body = await client.GetBalancesAsync(TestClients.Call, "uid-1", TestContext.Current.CancellationToken);

        Encoding.UTF8.GetString(body).ShouldBe("""{"balances":[]}""");
        handler.Requests.ShouldBe(2);
    }

    [Fact]
    public async Task GetBalances_WhenTheBankLimitsForLong_IsNotRetried()
    {
        var handler = new SequenceHandler(retryAfter: TimeSpan.FromHours(2), HttpStatusCode.TooManyRequests, HttpStatusCode.OK);
        using var host = BuildHost(handler);
        var client = host.Services.GetRequiredService<EnableBankingClient>();

        var exception = await Should.ThrowAsync<AspspRateLimitedException>(
            () => client.GetBalancesAsync(TestClients.Call, "uid-1", TestContext.Current.CancellationToken));

        exception.RetryAfter.ShouldBe(TimeSpan.FromHours(2));
        handler.Requests.ShouldBe(1);
    }

    [Fact]
    public async Task GetBalances_WhenTheBankLimitsBriefly_WaitsAndRetries()
    {
        var handler = new SequenceHandler(retryAfter: TimeSpan.Zero, HttpStatusCode.TooManyRequests, HttpStatusCode.OK);
        using var host = BuildHost(handler);
        var client = host.Services.GetRequiredService<EnableBankingClient>();

        await client.GetBalancesAsync(TestClients.Call, "uid-1", TestContext.Current.CancellationToken);

        handler.Requests.ShouldBe(2);
    }

    [Fact]
    public void Deserialize_ReadsAmountsAsDecimalAndDates()
    {
        const string json = """
            {"continuation_key":null,"transactions":[{"entry_reference":"r1","transaction_amount":{"currency":"EUR","amount":"-12.30"},
            "credit_debit_indicator":"DBIT","status":"BOOK","booking_date":"2026-01-02","remittance_information":["a","b"],
            "bank_transaction_code":{"code":"1","sub_code":"2"},"creditor":{"name":"Shop"},"unknown_field":1}]}
            """;

        var transaction = EnableBankingJson.Deserialize<TransactionsResponse>(Encoding.UTF8.GetBytes(json))
            .Transactions.ShouldHaveSingleItem();

        transaction.TransactionAmount.Amount.ShouldBe(-12.30m);
        transaction.BookingDate.ShouldBe(new DateOnly(2026, 1, 2));
        transaction.RemittanceInformation.ShouldBe(["a", "b"]);
        transaction.BankTransactionCode!.SubCode.ShouldBe("2");
        transaction.Creditor!.Name.ShouldBe("Shop");
    }

    // The real pipeline (ServiceDefaults + AddEnableBanking) over a fake network.
    private IHost BuildHost(HttpMessageHandler handler)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EnableBanking:Apps:0:Name"] = "test",
            ["EnableBanking:Apps:0:AppId"] = "app-id-1",
            ["EnableBanking:Apps:0:PrivateKeyPath"] = _keys.PrivateKeyPath,
            ["EnableBanking:RetryDelay"] = "00:00:00.010",
        });
        builder.AddServiceDefaults();
        builder.AddEnableBanking();
        builder.Services.AddHttpClient<EnableBankingClient>().ConfigurePrimaryHttpMessageHandler(() => handler);

        return builder.Build();
    }
}
