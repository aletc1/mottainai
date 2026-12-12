using System.Collections.Concurrent;
using System.Diagnostics;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.IntegrationTests.EnableBanking;

/// <summary>
/// Invariant 7 at the client: no IBAN, name, amount, remittance text, authorisation code, state, continuation key or JWT reaches a log line, an exception or
/// a trace tag. The responses are seeded with sentinels and every operation is run, failing ones included, through the real DI pipeline (the logging the
/// HttpClient factory adds by default prints URLs, which a test of the client class alone would never see).
/// </summary>
public class EnableBankingLogGuardTests
{
    private const string Uid = "abaeef0b-0dfd-9dab-a8db-677b70d4da4b";

    private static readonly string[] Sentinels =
    [
        "SENTINEL-NAME-Q7", "98765.43", "SENTINEL-REMIT-Z9", "ES9121000418450200051332", "SENTINEL-NOTE-W2", "SENTINEL-KEY-P5",
        "SENTINEL-CODE-K3", "SENTINEL-STATE-R1", "SENTINEL-URL-T4", "SENTINEL-ERROR-TEXT-M8", "SENTINEL-HASH-H6",
    ];

    private static readonly string SeededPage = $$"""
        {"transactions":[{"entry_reference":"E1","transaction_amount":{"currency":"EUR","amount":"98765.43"},"credit_debit_indicator":"DBIT","status":"BOOK",
        "booking_date":"2026-03-02","creditor":{"name":"SENTINEL-NAME-Q7"},"creditor_account":{"iban":"ES9121000418450200051332"},
        "remittance_information":["SENTINEL-REMIT-Z9"],"note":"SENTINEL-NOTE-W2"}],"continuation_key":"SENTINEL-KEY-P5"}
        """;

    [Fact]
    public async Task NothingSensitiveIsLogged_OnSuccessOrOnFailure()
    {
        var failing = false;
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = request =>
        {
            if (failing)
            {
                return request.Path switch
                {
                    "/sessions" => new FakeResponse(500, """{"message":"SENTINEL-ERROR-TEXT-M8 ES9121000418450200051332","detail":{"x":"SENTINEL-NAME-Q7"}}"""),
                    var p when p.EndsWith("/balances", StringComparison.Ordinal) => FakeResponse.Error(401, "EXPIRED_SESSION"),
                    _ => new FakeResponse(422, """{"message":"SENTINEL-ERROR-TEXT-M8 98765.43","error":"WRONG_REQUEST_PARAMETERS","detail":"SENTINEL-REMIT-Z9"}"""),
                };
            }

            return request.Path switch
            {
                "/auth" => FakeResponse.Ok("""{"url":"https://bank.example/auth?code=SENTINEL-URL-T4","authorization_id":"a-1"}"""),
                "/sessions" => FakeResponse.Ok("""{"session_id":"s-1","accounts":[{"uid":"u-1","identification_hash":"SENTINEL-HASH-H6","account_id":{"iban":"ES9121000418450200051332"}}],"aspsp":{"name":"Mock ASPSP","country":"ES"}}"""),
                var p when p.EndsWith("/balances", StringComparison.Ordinal) => FakeResponse.Ok("""{"balances":[{"balance_type":"ITBD","balance_amount":{"currency":"EUR","amount":"98765.43"}}]}"""),
                var p when p.EndsWith("/details", StringComparison.Ordinal) => FakeResponse.Ok("""{"uid":"u-1","name":"SENTINEL-NAME-Q7","account_id":{"iban":"ES9121000418450200051332"}}"""),
                _ => FakeResponse.Ok(SeededPage),
            };
        });
        var provider = context.Provider;
        var withPsu = EnableBankingTestContext.Call with { Psu = new PsuContext("203.0.113.9", "SENTINEL-NAME-Q7") };
        var thrown = new List<Exception>();

        async Task Run(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (BankProviderException exception)
            {
                thrown.Add(exception);
            }
        }

        // Successful calls.
        await Run(() => provider.StartAuthorisationAsync(new BankCall(EnableBankingTestContext.Connector),
            new AuthorisationRequest(new AspspRef("Mock ASPSP", "ES"), DateTimeOffset.UtcNow.AddDays(1), "SENTINEL-STATE-R1", "https://localhost:7443/banking/callback", "personal"),
            TestContext.Current.CancellationToken));
        await Run(() => provider.CompleteAuthorisationAsync(EnableBankingTestContext.Call, "SENTINEL-CODE-K3", TestContext.Current.CancellationToken));
        await Run(() => provider.GetAccountDetailsAsync(withPsu, Uid, TestContext.Current.CancellationToken));
        await Run(() => provider.GetBalancesAsync(withPsu, Uid, TestContext.Current.CancellationToken));
        await Run(() => provider.GetTransactionsPageAsync(withPsu, Uid, new TransactionsRequest(new DateOnly(2026, 1, 1), ContinuationKey: "SENTINEL-KEY-P5"), TestContext.Current.CancellationToken));

        // The same calls failing, with the bank's text full of sentinels.
        failing = true;
        await Run(() => provider.CompleteAuthorisationAsync(EnableBankingTestContext.Call, "SENTINEL-CODE-K3", TestContext.Current.CancellationToken));
        await Run(() => provider.GetBalancesAsync(withPsu, Uid, TestContext.Current.CancellationToken));
        await Run(() => provider.GetTransactionsPageAsync(withPsu, Uid, new TransactionsRequest(ContinuationKey: "SENTINEL-KEY-P5"), TestContext.Current.CancellationToken));

        thrown.Count.ShouldBe(3);
        var logs = context.Logs.Entries;
        logs.ShouldContain(e => e.Contains("Enable Banking call.", StringComparison.Ordinal) && e.Contains("operation=transactions", StringComparison.Ordinal), "the call line must exist, or this test proves nothing");

        var jwt = context.Server.Requests[0].Header("authorization")!["Bearer ".Length..];
        var everything = logs.Concat(thrown.Select(e => e.ToString())).ToList();
        foreach (var sentinel in Sentinels.Append(jwt).Append(jwt.Split('.')[2]))
        {
            everything.ShouldNotContain(entry => entry.Contains(sentinel, StringComparison.Ordinal), $"'{sentinel[..Math.Min(sentinel.Length, 12)]}...' reached a log line or an exception");
        }

        // No query string either: dates and continuation keys are in the URL.
        everything.ShouldNotContain(entry => entry.Contains("continuation_key", StringComparison.Ordinal) || entry.Contains("date_from", StringComparison.Ordinal));
    }

    /// <summary>OpenTelemetry already reports an outgoing URL as <c>...?*</c>; this keeps it that way across upgrades.</summary>
    [Fact]
    public async Task OutgoingQueryStringsDoNotReachTheTraces()
    {
        var activities = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Add,
        };
        ActivitySource.AddActivityListener(listener);
        await using var context = await EnableBankingTestContext.StartAsync(server => server.Route = _ => FakeResponse.Ok(SeededPage), startHost: true);

        await context.Provider.GetTransactionsPageAsync(
            EnableBankingTestContext.Call, Uid, new TransactionsRequest(new DateOnly(2026, 1, 1), ContinuationKey: "SENTINEL-KEY-P5"), TestContext.Current.CancellationToken);

        // The calls the client makes (source System.Net.Http); the fake API's own server activities are in the same process and are not ours.
        var http = activities.Where(a => a.Source.Name == "System.Net.Http" && a.GetTagItem("http.request.method") is not null).ToList();
        http.ShouldNotBeEmpty("no outgoing HTTP activity was captured, so the redaction was not exercised");
        var tags = http.SelectMany(a => a.TagObjects).Select(t => $"{t.Key}={t.Value}").ToList();
        tags.ShouldNotContain(tag => tag.Contains("SENTINEL-KEY-P5", StringComparison.Ordinal) || tag.Contains("continuation_key", StringComparison.Ordinal) || tag.Contains("date_from", StringComparison.Ordinal));
    }
}
