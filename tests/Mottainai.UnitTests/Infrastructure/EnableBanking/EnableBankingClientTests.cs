using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
        var client = CreateClient(handler);
        var query = new TransactionsQuery(new DateOnly(2025, 1, 31), null, "longest", "BOOK", "key 1");

        await client.GetTransactionsAsync(App(), "uid-1", query, psu: null, TestContext.Current.CancellationToken);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.RequestUri!.PathAndQuery.ShouldBe(
            "/accounts/uid-1/transactions?date_from=2025-01-31&strategy=longest&transaction_status=BOOK&continuation_key=key%201");
        request.Headers.Authorization!.Scheme.ShouldBe("Bearer");
        request.Headers.Authorization.Parameter!.Split('.').Length.ShouldBe(3);
        request.Headers.Contains("Psu-Ip-Address").ShouldBeFalse();
    }

    [Fact]
    public async Task GetBalances_SendsPsuHeadersOnlyWhenGiven()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"balances":[]}""");
        var client = CreateClient(handler);
        var psu = new PsuHeaders("127.0.0.1", "agent", "es");

        await client.GetBalancesAsync(App(), "uid-1", psu, TestContext.Current.CancellationToken);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Headers.GetValues("Psu-Ip-Address").ShouldHaveSingleItem().ShouldBe("127.0.0.1");
        request.Headers.GetValues("Psu-User-Agent").ShouldHaveSingleItem().ShouldBe("agent");
        request.Headers.GetValues("Psu-Accept-Language").ShouldHaveSingleItem().ShouldBe("es");
    }

    [Fact]
    public async Task Request_WhenTheApiFails_ThrowsWithTheStatusAndErrorCodeOnly()
    {
        var handler = new StubHandler(HttpStatusCode.UnprocessableEntity,
            """{"message":"secret bank text for ES0000000000000000000000","code":422,"error":"PSU_HEADER_NOT_PROVIDED"}""");
        var client = CreateClient(handler);

        var exception = await Should.ThrowAsync<EnableBankingException>(
            () => client.GetBalancesAsync(App(), "uid-1", psu: null, TestContext.Current.CancellationToken));

        exception.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        exception.ErrorCode.ShouldBe("PSU_HEADER_NOT_PROVIDED");
        exception.Message.ShouldNotContain("secret");
    }

    [Fact]
    public async Task Request_WhenTheErrorBodyIsNotJson_ThrowsWithoutAnErrorCode()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.BadGateway, "<html>bad gateway</html>"));

        var exception = await Should.ThrowAsync<EnableBankingException>(
            () => client.GetApplicationAsync(App(), TestContext.Current.CancellationToken));

        exception.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        exception.ErrorCode.ShouldBeNull();
    }

    [Fact]
    public async Task CreateSession_WhenTheApiFails_IsNeverRetried()
    {
        // The real pipeline (ServiceDefaults + AddEnableBanking): a retried POST would reuse the single-use code.
        var builder = Host.CreateApplicationBuilder();
        builder.AddServiceDefaults();
        builder.AddEnableBanking();
        var handler = new StubHandler(HttpStatusCode.ServiceUnavailable, "{}");
        builder.Services.AddHttpClient<EnableBankingClient>().ConfigurePrimaryHttpMessageHandler(() => handler);
        using var host = builder.Build();
        var client = host.Services.GetRequiredService<EnableBankingClient>();

        await Should.ThrowAsync<EnableBankingException>(
            () => client.CreateSessionAsync(App(), "code", TestContext.Current.CancellationToken));

        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public void Deserialize_ReadsAmountsAsDecimalAndDates()
    {
        const string json = """
            {"continuation_key":null,"transactions":[{"entry_reference":"r1","transaction_amount":{"currency":"EUR","amount":"-12.30"},
            "credit_debit_indicator":"DBIT","status":"BOOK","booking_date":"2026-01-02","remittance_information":["a","b"],
            "bank_transaction_code":{"code":"1","sub_code":"2"},"creditor":{"name":"Shop"},"unknown_field":1}]}
            """;

        var transaction = EnableBankingJson.Deserialize<TransactionsResponse>(System.Text.Encoding.UTF8.GetBytes(json))
            .Transactions.ShouldHaveSingleItem();

        transaction.TransactionAmount.Amount.ShouldBe(-12.30m);
        transaction.BookingDate.ShouldBe(new DateOnly(2026, 1, 2));
        transaction.RemittanceInformation.ShouldBe(["a", "b"]);
        transaction.BankTransactionCode!.SubCode.ShouldBe("2");
        transaction.Creditor!.Name.ShouldBe("Shop");
    }

    private static EnableBankingClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri(EnableBankingServiceCollectionExtensions.BaseUrl) },
            new EnableBankingJwtFactory(TimeProvider.System));

    private EnableBankingAppOptions App() => new()
    {
        Name = "test",
        AppId = "app-id-1",
        PrivateKeyPath = _keys.PrivateKeyPath,
        Environment = EnableBankingEnvironment.Sandbox,
    };
}
