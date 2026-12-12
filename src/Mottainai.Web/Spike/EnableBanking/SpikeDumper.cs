using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>
/// Downloads everything a session exposes and writes the raw JSON to disk: details, balances and every transaction page of
/// every account. Full history is usually available only for about an hour after authorisation, so this runs right after
/// the callback and can be re-run for a saved session.
/// </summary>
public sealed partial class SpikeDumper(EnableBankingClient client, ILogger<SpikeDumper> logger)
{
    private const int MaxPages = 500;
    private static readonly JsonSerializerOptions ManifestJson = new() { WriteIndented = true };

    public async Task<SpikeDumpResult> DumpAsync(
        EnableBankingAppOptions app, string sessionDirectory, SessionResponse session, PsuContext? psu, CancellationToken ct, DateOnly? dateFrom = null)
    {
        var directory = Path.Combine(sessionDirectory, $"dump-{DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}");
        Directory.CreateDirectory(directory);
        var run = new DumpRun(app, directory, psu);

        var accounts = new List<SpikeAccountDump>();
        for (var index = 0; index < session.Accounts.Count; index++)
        {
            var label = $"acc{index + 1:00}";
            Directory.CreateDirectory(Path.Combine(directory, label));
            try
            {
                accounts.Add(await DumpAccountAsync(run, label, session.Accounts[index].Uid, dateFrom, ct));
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                // One broken account (a disk error, an unexpected exception) must not cost the others: the history window is short.
                Record(run, label, "account", 0, 0, exception.GetType().Name, 0, "the account was skipped");
                accounts.Add(new SpikeAccountDump(label, 0, 0, false));
            }
        }

        var pages = accounts.Sum(a => a.TransactionPages);
        var errors = run.Errors.Values.Sum();
        LogDumpFinished(logger, session.SessionId, accounts.Count, pages, errors);

        return new SpikeDumpResult(directory, accounts, run.Errors);
    }

    private async Task<SpikeAccountDump> DumpAccountAsync(DumpRun run, string label, string uid, DateOnly? dateFrom, CancellationToken ct)
    {
        var accountDirectory = Path.Combine(run.Directory, label);

        var details = await CallAsync(run, label, "details", 0, null, psu => client.GetAccountDetailsAsync(run.Call(psu), uid, ct), ct);
        await WriteAsync(accountDirectory, "details.json", details, ct);
        var balances = await CallAsync(run, label, "balances", 0, null, psu => client.GetBalancesAsync(run.Call(psu), uid, ct), ct);
        await WriteAsync(accountDirectory, "balances.json", balances, ct);

        // "longest" asks the API for the deepest history the bank allows, but the Mock ASPSP returned nothing for it while
        // holding years of data. So if it fails or comes back empty, walk down a ladder of explicit windows (deepest first;
        // a bank refuses a window it cannot serve) and stop at the first one that returns transactions. A caller-given date
        // skips "longest" and uses only that date. Whatever was needed is recorded as a fallback.
        var usedFallback = dateFrom is not null;
        var main = (Pages: 0, Transactions: 0);
        if (dateFrom is null)
        {
            main = await DumpTransactionsAsync(run, label, uid, "longest", new TransactionsRequest(Strategy: TransactionsStrategy.Longest), ct);
            usedFallback = main.Transactions == 0;
        }

        if (usedFallback)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            DateOnly[] windows = dateFrom is { } given ? [given] : [today.AddYears(-10), today.AddYears(-5), today.AddYears(-2), today.AddYears(-1), today.AddDays(-90)];
            foreach (var from in windows)
            {
                var fallback = await DumpTransactionsAsync(run, label, uid, "default", new TransactionsRequest(DateFrom: from), ct);
                main = (main.Pages + fallback.Pages, main.Transactions + fallback.Transactions);
                if (fallback.Transactions > 0)
                {
                    break;
                }
            }
        }

        // Whether pending items come back by default is itself a finding, so ask for them explicitly as well.
        var pending = await DumpTransactionsAsync(run, label, uid, "pdng", new TransactionsRequest(Status: BankTransactionStatusFilter.Pending), ct);

        return new SpikeAccountDump(label, main.Pages + pending.Pages, main.Transactions + pending.Transactions, usedFallback);
    }

    private async Task<(int Pages, int Transactions)> DumpTransactionsAsync(
        DumpRun run, string label, string uid, string pass, TransactionsRequest baseQuery, CancellationToken ct)
    {
        var pages = 0;
        var transactions = 0;
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        string? key = null;

        while (pages < MaxPages)
        {
            var query = baseQuery with { ContinuationKey = key };
            var body = await CallAsync(run, label, $"transactions-{pass}", pages + 1, null, psu => client.GetTransactionsAsync(run.Call(psu), uid, query, ct), ct);
            if (body is null)
            {
                break;
            }

            pages++;
            await WriteAsync(Path.Combine(run.Directory, label), $"transactions-{pass}-page-{pages:000}.json", body, ct);

            TransactionsResponse? page = null;
            try
            {
                page = EnableBankingJson.Deserialize<TransactionsResponse>(body);
            }
            catch (JsonException)
            {
                Record(run, label, $"transactions-{pass}", pages, 200, "UNPARSEABLE_PAGE", 0, "the raw page was kept");
            }

            transactions += page?.Transactions.Count ?? 0;

            // An empty page can still carry a key, so only a missing or repeated key ends the loop.
            key = page?.ContinuationKey;
            if (string.IsNullOrEmpty(key) || !seenKeys.Add(key))
            {
                break;
            }
        }

        return (pages, transactions);
    }

    /// <summary>
    /// Runs one call and records it. A bank that rejects the PSU headers is retried without them. Failures are recorded
    /// and returned as <c>null</c>: one failing call must not stop the rest of the dump.
    /// </summary>
    private static async Task<byte[]?> CallAsync(
        DumpRun run, string label, string call, int page, string? note, Func<PsuContext?, Task<byte[]>> action, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var psu = run.Psu;
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var body = await action(psu);
                Record(run, label, call, page, 200, null, stopwatch.ElapsedMilliseconds, note);

                return body;
            }
            catch (PsuHeadersRejectedException exception) when (attempt == 0 && psu is not null)
            {
                Record(run, label, call, page, exception.Details.HttpStatus ?? 0, Code(exception), stopwatch.ElapsedMilliseconds, "retried without PSU headers");

                // The bank does not accept them: stop sending them for the rest of the run instead of failing every call twice.
                run.Psu = null;
            }
            catch (BankProviderException exception)
            {
                Record(run, label, call, page, exception.Details.HttpStatus ?? 0, Code(exception), stopwatch.ElapsedMilliseconds, note);

                return null;
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                // Timeouts and open circuits surface as Polly exceptions, not as HttpRequestException: record whatever it is.
                Record(run, label, call, page, 0, exception.GetType().Name, stopwatch.ElapsedMilliseconds, note);

                return null;
            }
        }
    }

    private static string? Code(BankProviderException exception) => exception.Details.ProviderErrorCode ?? exception.Reason;

    private static void Record(DumpRun run, string label, string call, int page, int httpStatus, string? errorCode, long elapsedMs, string? note)
    {
        run.Manifest.Add(new SpikeManifestEntry(label, call, page, httpStatus, errorCode, elapsedMs, note));
        if (errorCode is not null)
        {
            run.Errors[errorCode] = run.Errors.GetValueOrDefault(errorCode) + 1;
        }

        // Rewritten after every call so a crash or a closed tab still leaves a usable manifest.
        File.WriteAllText(Path.Combine(run.Directory, "manifest.json"), JsonSerializer.Serialize(run.Manifest, ManifestJson));
    }

    private static async Task WriteAsync(string directory, string fileName, byte[]? body, CancellationToken ct)
    {
        if (body is not null)
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, fileName), body, ct);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Spike dump finished. session={SessionId} accounts={Accounts} transactionPages={Pages} errors={Errors}")]
    private static partial void LogDumpFinished(ILogger logger, string sessionId, int accounts, int pages, int errors);

    private sealed class DumpRun(EnableBankingAppOptions app, string directory, PsuContext? psu)
    {
        public EnableBankingAppOptions App { get; } = app;

        public BankCall Call(PsuContext? psu) => new(App.ToConnector(), null, psu);

        public string Directory { get; } = directory;

        public PsuContext? Psu { get; set; } = psu;

        public List<SpikeManifestEntry> Manifest { get; } = [];

        public Dictionary<string, int> Errors { get; } = [];
    }
}
