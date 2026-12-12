using System.Text.Json;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.EnableBanking;

/// <summary>
/// The client through its real pipeline against a fake Enable Banking that verifies every JWT. The Mock ASPSP responses are the captured fixtures; the
/// pending, empty-page and error scenarios use the synthetic ones (tests/fixtures/enablebanking/synthetic), written by hand.
/// </summary>
public class EnableBankingContractTests
{
    private const string Uid = "abaeef0b-0dfd-9dab-a8db-677b70d4da4b";
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheWholeMockAspspFlow_IsReadWithSignedRequests()
    {
        var pages = FixturePaths.MockAspspPages();
        var nextPage = pages.Select((json, i) => (Key: KeyOf(json), Index: i)).Where(p => p.Key is not null).ToDictionary(p => p.Key!, p => pages[p.Index + 1]);
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = request => (request.Method, request.Path) switch
        {
            ("POST", "/sessions") => FakeResponse.Ok(FixturePaths.Read("mock-aspsp", "session.json")),
            ("GET", var p) when p.EndsWith("/details", StringComparison.Ordinal) => FakeResponse.Ok(FixturePaths.Read("mock-aspsp", "acc01", "details.json")),
            ("GET", var p) when p.EndsWith("/balances", StringComparison.Ordinal) => FakeResponse.Ok(FixturePaths.Read("mock-aspsp", "acc01", "balances.json")),
            ("GET", var p) when p.EndsWith("/transactions", StringComparison.Ordinal) =>
                FakeResponse.Ok(request.Parameter("continuation_key") is { } key ? nextPage[key] : pages[0]),
            _ => FakeResponse.Error(404, "NOT_FOUND"),
        });
        var provider = context.Provider;

        var session = await provider.CompleteAuthorisationAsync(EnableBankingTestContext.Call, "code-123", Ct);
        var account = await provider.GetAccountDetailsAsync(EnableBankingTestContext.Call, session.Accounts[0].Uid, Ct);
        var balances = await provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct);
        var received = new List<NormalizedTransactionsPage>();
        await foreach (var page in TransactionPaging.ReadAllAsync(provider, EnableBankingTestContext.Call, Uid, new TransactionsRequest(), Ct))
        {
            received.Add(page);
        }

        session.SessionId.ShouldBe("94bd4d63-b0f7-bf3e-d008-cbaad836c423");
        account.IbanMasked!.Value.Value.ShouldBe("DK77 **** **** **** 0001");
        balances.Count.ShouldBe(3);
        received.Count.ShouldBe(6);
        received.Sum(p => p.Transactions.Count).ShouldBe(55);
        received.SelectMany(p => p.Skipped).ShouldBeEmpty();
        context.Server.Requests.Where(r => r.Path.EndsWith("/transactions", StringComparison.Ordinal)).Select(r => r.Parameter("continuation_key"))
            .ShouldBe([null, .. pages.Select(KeyOf).Where(k => k is not null)]);
    }

    [Fact]
    public async Task APendingTransaction_IsReadAsPending_AndLaterAsBooked()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = request => request.Parameter("transaction_status") == "PDNG"
            ? FakeResponse.Ok(FixturePaths.Read("synthetic", "pending-page.json"))
            : FakeResponse.Ok(FixturePaths.Read("synthetic", "booked-page.json")));

        var pending = (await context.Provider.GetTransactionsPageAsync(EnableBankingTestContext.Call, Uid, new TransactionsRequest(Status: BankTransactionStatusFilter.Pending), Ct))
            .Transactions.ShouldHaveSingleItem();
        var booked = (await context.Provider.GetTransactionsPageAsync(EnableBankingTestContext.Call, Uid, new TransactionsRequest(Status: BankTransactionStatusFilter.Booked), Ct))
            .Transactions.ShouldHaveSingleItem();

        pending.Status.ShouldBe(TransactionStatus.Pending);
        pending.EntryReference.ShouldBeNull();
        pending.BookingDateSource.ShouldBe(BookingDateSource.Transaction);
        booked.Status.ShouldBe(TransactionStatus.Booked);
        booked.EntryReference.ShouldBe("SYN0000001");
        booked.BookingDateSource.ShouldBe(BookingDateSource.Booking);
        booked.Amount.ShouldBe(pending.Amount);
        booked.Amount.Amount.ShouldBe(-23.40m);
    }

    [Fact]
    public async Task AnEmptyPageThatStillHasAKey_IsFollowedToTheEnd()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = request => FakeResponse.Ok(
            request.Parameter("continuation_key") == "synthetic-key-2" ? FixturePaths.Read("synthetic", "last-page.json") : FixturePaths.Read("synthetic", "empty-page-with-key.json")));

        var pages = new List<NormalizedTransactionsPage>();
        await foreach (var page in TransactionPaging.ReadAllAsync(context.Provider, EnableBankingTestContext.Call, Uid, new TransactionsRequest(), Ct))
        {
            pages.Add(page);
        }

        pages.Count.ShouldBe(2);
        pages[0].Transactions.ShouldBeEmpty();
        var credit = pages[1].Transactions.ShouldHaveSingleItem();
        credit.Amount.Amount.ShouldBe(1200.00m);
        credit.CounterpartyName.ShouldBe("EMPRESA FICTICIA SL");
        credit.CounterpartyIbanMasked!.Value.Value.ShouldBe("ES00 **** **** **** 0001");
        credit.CounterpartyIbanHash.ShouldNotBeNull();
    }

    [Fact]
    public async Task AnEmptyResult_IsOneEmptyPage()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Ok(FixturePaths.Read("synthetic", "empty-result.json")));

        var page = await context.Provider.GetTransactionsPageAsync(EnableBankingTestContext.Call, Uid, new TransactionsRequest(), Ct);

        page.Transactions.ShouldBeEmpty();
        page.ContinuationKey.ShouldBeNull();
    }

    [Fact]
    public async Task TheConnectorTheBanksAndTheSessionStatus_AreRead()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = request => request.Path switch
        {
            "/application" => FakeResponse.Ok(FixturePaths.Read("synthetic", "application.json")),
            "/aspsps" => FakeResponse.Ok(FixturePaths.Read("synthetic", "aspsps.json")),
            _ => FakeResponse.Ok(FixturePaths.Read("synthetic", "session-status.json")),
        });

        var application = await context.Provider.ValidateConnectorAsync(EnableBankingTestContext.Connector, Ct);
        var banks = await context.Provider.ListAspspsAsync(EnableBankingTestContext.Connector, "ES", Ct);
        var accounts = await context.Provider.ListAccountsAsync(EnableBankingTestContext.Call, "s-1", Ct);
        var status = await context.Provider.GetSessionAsync(EnableBankingTestContext.Call, "s-1", Ct);

        application.Active.ShouldBeTrue();
        application.Environment.ShouldBe("SANDBOX");
        banks.Select(b => b.Ref.Name).ShouldBe(["Mock ASPSP", "Banco Ficticio"]);
        banks[1].RequiredPsuHeaders.ShouldBe(["Psu-Ip-Address"]);
        accounts.ShouldHaveSingleItem().IdentificationHash.ShouldBe("SYNTHETICHASH==");
        status.State.ShouldBe(BankSessionState.Authorized);
        context.Server.Requests.First(r => r.Path == "/aspsps").Parameter("country").ShouldBe("ES");
    }

    [Fact]
    public async Task StartingAnAuthorisation_SendsTheDocumentedBody_AndReadsTheUrl()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ =>
            FakeResponse.Ok("""{"url":"https://bank.example/authorise?x=1","authorization_id":"auth-1","psu_id_hash":"h"}"""));

        var started = await context.Provider.StartAuthorisationAsync(
            new BankCall(EnableBankingTestContext.Connector),
            new AuthorisationRequest(new AspspRef("Mock ASPSP", "ES"), new DateTimeOffset(2026, 8, 1, 10, 0, 0, TimeSpan.Zero), "state-1", "https://localhost:7443/banking/callback", "personal", "es"),
            Ct);

        started.AuthorizationId.ShouldBe("auth-1");
        started.Url.ShouldBe("https://bank.example/authorise?x=1");
        using var body = JsonDocument.Parse(context.Server.Requests.Single().Body);
        body.RootElement.GetProperty("aspsp").GetProperty("name").GetString().ShouldBe("Mock ASPSP");
        body.RootElement.GetProperty("access").GetProperty("valid_until").GetString().ShouldStartWith("2026-08-01T10:00:00");
        body.RootElement.GetProperty("state").GetString().ShouldBe("state-1");
        body.RootElement.GetProperty("redirect_url").GetString().ShouldBe("https://localhost:7443/banking/callback");
        body.RootElement.GetProperty("psu_type").GetString().ShouldBe("personal");
        body.RootElement.GetProperty("language").GetString().ShouldBe("es");
    }

    [Fact]
    public async Task RevokingASession_SendsADeleteWithThePsuHeaders()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Ok("""{"message":"OK"}"""));

        await context.Provider.RevokeSessionAsync(EnableBankingTestContext.Call with { Psu = new PsuContext("203.0.113.9", "agent") }, "s-1", Ct);

        var request = context.Server.Requests.Single();
        request.Method.ShouldBe("DELETE");
        request.Path.ShouldBe("/sessions/s-1");
        request.Header("psu-ip-address").ShouldBe("203.0.113.9");
    }

    [Fact]
    public async Task PsuHeaders_AreSentWhenGiven_AndTheBankCanRefuseTheirAbsence()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = request => request.Has("psu-ip-address") && request.Has("psu-user-agent")
            ? FakeResponse.Ok("""{"balances":[]}""")
            : FakeResponse.Error(422, "PSU_HEADER_NOT_PROVIDED"));

        await Should.ThrowAsync<PsuHeadersRejectedException>(() => context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct));
        (await context.Provider.GetBalancesAsync(EnableBankingTestContext.Call with { Psu = new PsuContext("203.0.113.9", "agent") }, Uid, Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task APeriodTheBankCannotServe_HasItsOwnException()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Error(422, "WRONG_TRANSACTIONS_PERIOD"));

        await Should.ThrowAsync<TransactionsPeriodRejectedException>(
            () => context.Provider.GetTransactionsPageAsync(EnableBankingTestContext.Call, Uid, new TransactionsRequest(new DateOnly(2000, 1, 1)), Ct));
    }

    [Fact]
    public async Task AnExpiredSession_AndARevokedOne_AreTold()
    {
        await using var expired = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Error(401, "EXPIRED_SESSION"));
        await using var revoked = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Error(401, "REVOKED_SESSION"));

        await Should.ThrowAsync<SessionExpiredException>(() => expired.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct));
        await Should.ThrowAsync<SessionRevokedException>(() => revoked.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct));
    }

    [Fact]
    public async Task ALongRateLimit_IsReportedAtOnce_WithoutRetrying()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.WithRetryAfter(429, "ASPSP_RATE_LIMIT_EXCEEDED", 7200));

        var exception = await Should.ThrowAsync<AspspRateLimitedException>(() => context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct));

        exception.RetryAfter.ShouldBe(TimeSpan.FromHours(2));
        context.Server.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AShortRateLimit_IsWaitedOutAndRetried()
    {
        var calls = 0;
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ =>
            Interlocked.Increment(ref calls) == 1 ? FakeResponse.WithRetryAfter(429, "ASPSP_RATE_LIMIT_EXCEEDED", 0) : FakeResponse.Ok("""{"balances":[]}"""));

        (await context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct)).ShouldBeEmpty();

        context.Server.Requests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AServerError_ThenSuccess_IsRetriedOnAGet()
    {
        var calls = 0;
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ =>
            Interlocked.Increment(ref calls) == 1 ? FakeResponse.Error(503, "ASPSP_ERROR") : FakeResponse.Ok("""{"balances":[]}"""));

        (await context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct)).ShouldBeEmpty();

        context.Server.Requests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AServerErrorWithALongRetryAfter_IsNotWaitedFor()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.WithRetryAfter(503, "ASPSP_ERROR", 3600));

        await Should.ThrowAsync<AspspUnavailableException>(() => context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct));

        context.Server.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task APersistentServerError_IsRetriedThreeTimesThenReported()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Error(500, "ASPSP_ERROR"));

        await Should.ThrowAsync<AspspUnavailableException>(() => context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct));

        context.Server.Requests.Count.ShouldBe(4);
    }

    [Fact]
    public async Task APostIsNeverRetried_NotEvenTheSingleUseCode()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Error(503, "ASPSP_ERROR"));

        await Should.ThrowAsync<AspspUnavailableException>(() => context.Provider.CompleteAuthorisationAsync(EnableBankingTestContext.Call, "code-123", Ct));
        await Should.ThrowAsync<AspspUnavailableException>(() => context.Provider.StartAuthorisationAsync(
            new BankCall(EnableBankingTestContext.Connector),
            new AuthorisationRequest(new AspspRef("Mock ASPSP", "ES"), DateTimeOffset.UtcNow.AddDays(1), "s", "https://localhost:7443/banking/callback", "personal"), Ct));

        context.Server.Requests.Select(r => r.Path).ShouldBe(["/sessions", "/auth"]);
    }

    [Theory]
    [InlineData("""{"transactions":"not an array"}""")]
    [InlineData("""{"continuation_key":null}""")]
    [InlineData("this is not json")]
    [InlineData("")]
    public async Task AMalformedPayload_IsAProviderErrorThatDoesNotQuoteIt(string body)
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Ok(body));

        var exception = await Should.ThrowAsync<ProviderErrorException>(
            () => context.Provider.GetTransactionsPageAsync(EnableBankingTestContext.Call, Uid, new TransactionsRequest(), Ct));

        exception.Reason.ShouldBe("MALFORMED_RESPONSE");
        exception.Details.Operation.ShouldBe("transactions");
    }

    [Fact]
    public async Task AnUnknownApplicationId_IsAMisconfiguredConnector()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Ok("{}"), registeredAppId: "some-other-application");

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(() => context.Provider.ValidateConnectorAsync(EnableBankingTestContext.Connector, Ct));

        exception.Details.HttpStatus.ShouldBe(403);
        context.Server.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AWrongSignature_IsAMisconfiguredConnector()
    {
        using var otherKey = System.Security.Cryptography.RSA.Create(2048);
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Ok("{}"), registeredKey: otherKey);

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(() => context.Provider.ValidateConnectorAsync(EnableBankingTestContext.Connector, Ct));

        exception.Details.HttpStatus.ShouldBe(401);
    }

    [Fact]
    public async Task TheJwtIsSignedOnceAndReusedAcrossCalls()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Ok("""{"balances":[]}"""));

        for (var i = 0; i < 3; i++)
        {
            await context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, Ct);
        }

        context.Server.Requests.Select(r => r.Header("authorization")).Distinct().Count().ShouldBe(1);
    }

    [Fact]
    public async Task CancellingACall_StaysACancellation()
    {
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ =>
        {
            Thread.Sleep(1500);

            return FakeResponse.Ok("""{"balances":[]}""");
        });
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        source.CancelAfter(100);

        await Should.ThrowAsync<OperationCanceledException>(() => context.Provider.GetBalancesAsync(EnableBankingTestContext.Call, Uid, source.Token));
    }

    private static string? KeyOf(string pageJson)
    {
        using var document = JsonDocument.Parse(pageJson);

        return document.RootElement.GetProperty("continuation_key").GetString();
    }
}
