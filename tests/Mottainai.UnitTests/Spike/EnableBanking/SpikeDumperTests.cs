using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Mottainai.UnitTests.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Models;
using Mottainai.Web.Spike.EnableBanking;

namespace Mottainai.UnitTests.Spike.EnableBanking;

public sealed class SpikeDumperTests : IDisposable
{
    private readonly TestKeys _keys = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"mottainai-dump-{Guid.NewGuid():N}");

    public void Dispose()
    {
        _keys.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task DumpAsync_FollowsTheContinuationKeyAndWritesOneFilePerPage()
    {
        var handler = new RoutingHandler(request => request.Query switch
        {
            var q when q.Contains("strategy=longest") && !q.Contains("continuation_key") => Ok("""{"transactions":[{},{}],"continuation_key":"k1"}"""),
            var q when q.Contains("continuation_key=k1") => Ok("""{"transactions":[{}],"continuation_key":null}"""),
            _ => Ok("""{"transactions":[],"continuation_key":null}"""),
        });

        var result = await DumpAsync(handler);

        var account = result.Accounts.ShouldHaveSingleItem();
        account.Transactions.ShouldBe(3);
        account.UsedFallback.ShouldBeFalse();
        var accountDirectory = Path.Combine(result.Directory, "acc01");
        File.Exists(Path.Combine(accountDirectory, "details.json")).ShouldBeTrue();
        File.Exists(Path.Combine(accountDirectory, "balances.json")).ShouldBeTrue();
        File.Exists(Path.Combine(accountDirectory, "transactions-longest-page-001.json")).ShouldBeTrue();
        File.Exists(Path.Combine(accountDirectory, "transactions-longest-page-002.json")).ShouldBeTrue();
        File.Exists(Path.Combine(accountDirectory, "transactions-pdng-page-001.json")).ShouldBeTrue();
        File.Exists(Path.Combine(result.Directory, "manifest.json")).ShouldBeTrue();
    }

    [Fact]
    public async Task DumpAsync_KeepsTheRawBodyIncludingFieldsTheModelsDoNotKnow()
    {
        var handler = new RoutingHandler(_ => Ok("""{"transactions":[{"brand_new_field":"x"}],"continuation_key":null}"""));

        var result = await DumpAsync(handler);

        var raw = await File.ReadAllTextAsync(Path.Combine(result.Directory, "acc01", "transactions-longest-page-001.json"), TestContext.Current.CancellationToken);
        raw.ShouldContain("brand_new_field");
    }

    [Fact]
    public async Task DumpAsync_StopsWhenTheBankRepeatsAContinuationKey()
    {
        var handler = new RoutingHandler(request => request.Query.Contains("strategy=longest")
            ? Ok("""{"transactions":[{}],"continuation_key":"same"}""")
            : Ok("""{"transactions":[],"continuation_key":null}"""));

        var result = await DumpAsync(handler);

        // First page returns "same"; the second returns "same" again, which ends the loop.
        result.Accounts.ShouldHaveSingleItem().Transactions.ShouldBe(2);
    }

    [Fact]
    public async Task DumpAsync_WhenLongestIsRefused_FallsBackToAnExplicitWindow()
    {
        var handler = new RoutingHandler(request => request.Query.Contains("strategy=longest")
            ? (HttpStatusCode.UnprocessableEntity, """{"error":"WRONG_REQUEST_PARAMETERS"}""")
            : Ok("""{"transactions":[{}],"continuation_key":null}"""));

        var result = await DumpAsync(handler);

        var account = result.Accounts.ShouldHaveSingleItem();
        account.UsedFallback.ShouldBeTrue();
        account.Transactions.ShouldBeGreaterThan(0);
        result.Errors["WRONG_REQUEST_PARAMETERS"].ShouldBe(1);
        handler.Requests.ShouldContain(r => r.Query.Contains("strategy=default") && r.Query.Contains("date_from="));
    }

    [Fact]
    public async Task DumpAsync_WhenTheBankRejectsPsuHeaders_RetriesWithoutThem()
    {
        var handler = new RoutingHandler(request => request.HasPsuHeader
            ? (HttpStatusCode.UnprocessableEntity, """{"error":"PSU_HEADER_INVALID"}""")
            : Ok("""{"transactions":[],"continuation_key":null}"""));

        var result = await DumpAsync(handler, new PsuHeaders("127.0.0.1", "agent", "es"));

        result.Errors["PSU_HEADER_INVALID"].ShouldBeGreaterThan(0);
        handler.Requests.ShouldContain(r => !r.HasPsuHeader && r.Path.EndsWith("/balances", StringComparison.Ordinal));

        // Once the bank refused them they are not sent again: only the very first call carried the headers.
        handler.Requests.Count(r => r.HasPsuHeader).ShouldBe(1);
        File.Exists(Path.Combine(result.Directory, "acc01", "balances.json")).ShouldBeTrue();
    }

    [Fact]
    public async Task DumpAsync_WhenACallFails_RecordsItAndContinues()
    {
        var handler = new RoutingHandler(request => request.Path.EndsWith("/details", StringComparison.Ordinal)
            ? (HttpStatusCode.Forbidden, """{"error":"ACCESS_DENIED"}""")
            : Ok("""{"transactions":[{}],"continuation_key":null}"""));

        var result = await DumpAsync(handler);

        result.Errors["ACCESS_DENIED"].ShouldBe(1);
        result.Accounts.ShouldHaveSingleItem().Transactions.ShouldBeGreaterThan(0);
        File.Exists(Path.Combine(result.Directory, "acc01", "details.json")).ShouldBeFalse();
    }

    [Fact]
    public async Task DumpAsync_WhenACallTimesOut_RecordsItAndKeepsDownloading()
    {
        var handler = new RoutingHandler(request => request.Path.EndsWith("/balances", StringComparison.Ordinal)
            ? throw new TimeoutException()
            : Ok("""{"transactions":[{}],"continuation_key":null}"""));

        var result = await DumpAsync(handler);

        result.Errors["TimeoutException"].ShouldBe(1);
        result.Accounts.ShouldHaveSingleItem().Transactions.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task DumpAsync_WhenOneAccountThrows_StillDumpsTheNext()
    {
        var handler = new RoutingHandler(request => request.Path.Contains("/accounts/uid-1/", StringComparison.Ordinal)
            ? throw new InvalidOperationException()
            : Ok("""{"transactions":[{}],"continuation_key":null}"""));
        var client = new EnableBankingClient(
            new HttpClient(handler) { BaseAddress = new Uri(EnableBankingServiceCollectionExtensions.BaseUrl) }, new EnableBankingJwtFactory(TimeProvider.System));
        var app = new EnableBankingAppOptions { Name = "test", AppId = "id", PrivateKeyPath = _keys.PrivateKeyPath };
        var session = new SessionResponse("s-1", [new SessionAccount("uid-1", "CACC", "EUR", null, null), new SessionAccount("uid-2", "CACC", "EUR", null, null)]);

        var result = await new SpikeDumper(client, NullLogger<SpikeDumper>.Instance).DumpAsync(app, _root, session, null, TestContext.Current.CancellationToken);

        result.Accounts.Count.ShouldBe(2);
        result.Accounts[1].Transactions.ShouldBeGreaterThan(0);
        result.Errors["InvalidOperationException"].ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task DumpAsync_WhenLongestReturnsNothing_FallsBackToAnExplicitWindow()
    {
        var handler = new RoutingHandler(request => request.Query.Contains("strategy=default") && request.Query.Contains("date_from=")
            ? Ok("""{"transactions":[{},{}],"continuation_key":null}""")
            : Ok("""{"transactions":[],"continuation_key":null}"""));

        var result = await DumpAsync(handler);

        var account = result.Accounts.ShouldHaveSingleItem();
        account.UsedFallback.ShouldBeTrue();
        account.Transactions.ShouldBe(2);
    }

    [Fact]
    public async Task DumpAsync_WhenTheDeepestWindowIsRefused_WalksDownTheLadderUntilOneWorks()
    {
        var tenYearsAgo = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-10).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var handler = new RoutingHandler(request => request.Query.Contains("date_from=" + tenYearsAgo)
            ? (HttpStatusCode.UnprocessableEntity, """{"error":"WRONG_TRANSACTIONS_PERIOD"}""")
            : request.Query.Contains("strategy=default") && request.Query.Contains("date_from=")
                ? Ok("""{"transactions":[{}],"continuation_key":null}""")
                : Ok("""{"transactions":[],"continuation_key":null}"""));

        var result = await DumpAsync(handler);

        result.Accounts.ShouldHaveSingleItem().Transactions.ShouldBe(1);
        result.Errors["WRONG_TRANSACTIONS_PERIOD"].ShouldBe(1);
        handler.Requests.Count(r => r.Query.Contains("strategy=default") && r.Query.Contains("date_from=")).ShouldBe(2);
    }

    [Fact]
    public async Task DumpAsync_WithAnExplicitDate_SkipsLongestAndUsesThatDate()
    {
        var handler = new RoutingHandler(_ => Ok("""{"transactions":[{}],"continuation_key":null}"""));

        await DumpAsync(handler, dateFrom: new DateOnly(2021, 1, 1));

        handler.Requests.ShouldNotContain(r => r.Query.Contains("strategy=longest"));
        handler.Requests.ShouldContain(r => r.Query.Contains("strategy=default") && r.Query.Contains("date_from=2021-01-01"));
    }

    private async Task<SpikeDumpResult> DumpAsync(RoutingHandler handler, PsuHeaders? psu = null, DateOnly? dateFrom = null)
    {
        var client = new EnableBankingClient(
            new HttpClient(handler) { BaseAddress = new Uri(EnableBankingServiceCollectionExtensions.BaseUrl) },
            new EnableBankingJwtFactory(TimeProvider.System));
        var app = new EnableBankingAppOptions { Name = "test", AppId = "id", PrivateKeyPath = _keys.PrivateKeyPath };
        var session = new SessionResponse("s-1", [new SessionAccount("uid-1", "CACC", "EUR", null, null)]);
        var dumper = new SpikeDumper(client, NullLogger<SpikeDumper>.Instance);

        return await dumper.DumpAsync(app, _root, session, psu, TestContext.Current.CancellationToken, dateFrom);
    }

    private static (HttpStatusCode, string) Ok(string body) => (HttpStatusCode.OK, body);

    private sealed record RecordedRequest(string Path, string Query, bool HasPsuHeader);

    private sealed class RoutingHandler(Func<RecordedRequest, (HttpStatusCode Status, string Body)> route) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var recorded = new RecordedRequest(
                request.RequestUri!.AbsolutePath, Uri.UnescapeDataString(request.RequestUri.Query), request.Headers.Contains("Psu-Ip-Address"));
            Requests.Add(recorded);
            var (status, body) = route(recorded);

            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
