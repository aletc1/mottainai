using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// Yahoo Finance for the INV-4 probe: cookie and crumb as the application does it, its own pace, and a disk cache under <c>.market-data/yahoo-fundamentals/</c> (an answer, including a
/// 404, is kept, so a run can be resumed or repeated without calling again). A 429 pauses the run and, after repeated ones, stops it: what was not fetched is "not measured", never "no".
/// </summary>
internal sealed partial class YahooClient : IDisposable
{
    private const string UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
    private readonly HttpClient _http;
    private readonly CookieContainer _cookies = new();
    private readonly double _minimumGapSeconds;
    private readonly Random _random = new(Sampling.Seed);
    private string? _crumb;
    private DateTime _last = DateTime.MinValue;
    private int _consecutive429;

    public YahooClient(double requestsPerMinute)
    {
        _minimumGapSeconds = 60.0 / requestsPerMinute;
        Folder = Directory.CreateDirectory(Path.Combine(ToolHost.DataFolder(), "yahoo-fundamentals")).FullName;
        _http = new HttpClient(new SocketsHttpHandler { UseCookies = true, CookieContainer = _cookies, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(60) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public string Folder { get; }

    /// <summary>The pace probe wants the first 429, not a pause and a retry.</summary>
    public bool StopAtFirst429 { get; init; }

    /// <summary>Network calls made (cache hits are not counted).</summary>
    public int Requests { get; private set; }

    public int Throttled { get; private set; }

    /// <summary>Set after repeated 429s: the run stops asking and reports what it has.</summary>
    public bool Blocked { get; private set; }

    public static string Safe(string value) => Unsafe().Replace(value, "_");

    public string CachePath(string cacheName) => Path.Combine(Folder, cacheName);

    public Task<Reply> TimeseriesAsync(string symbol, string kind, IEnumerable<string> types, bool crumb, string? cacheName, CancellationToken cancellationToken)
    {
        var start = DateTimeOffset.UtcNow.AddYears(-12).ToUnixTimeSeconds();
        var end = DateTimeOffset.UtcNow.AddDays(2).ToUnixTimeSeconds();
        var path = $"https://query1.finance.yahoo.com/ws/fundamentals-timeseries/v1/finance/timeseries/{Uri.EscapeDataString(symbol)}?symbol={Uri.EscapeDataString(symbol)}&type={string.Join(',', types)}&merge=false&period1={start}&period2={end}";

        return GetAsync(path, cacheName ?? $"ts/{kind}/{Safe(symbol)}.json", crumb, cancellationToken);
    }

    public Task<Reply> SummaryAsync(string symbol, string modules, bool crumb, string? cacheName, CancellationToken cancellationToken) =>
        GetAsync($"https://query2.finance.yahoo.com/v10/finance/quoteSummary/{Uri.EscapeDataString(symbol)}?modules={modules}", cacheName ?? $"qs/{Safe(modules)}/{Safe(symbol)}.json", crumb, cancellationToken);

    public Task<Reply> QuoteAsync(IReadOnlyList<string> symbols, string cacheName, CancellationToken cancellationToken) =>
        GetAsync($"https://query1.finance.yahoo.com/v7/finance/quote?symbols={Uri.EscapeDataString(string.Join(',', symbols))}", cacheName, true, cancellationToken);

    public async Task<Reply> GetAsync(string url, string cacheName, bool crumb, CancellationToken cancellationToken)
    {
        var path = CachePath(cacheName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path) && new FileInfo(path).Length > 0)
        {
            var cached = await File.ReadAllTextAsync(path, cancellationToken);
            var status = cached.StartsWith("{\"__status\":", StringComparison.Ordinal) ? int.Parse(StatusPattern().Match(cached).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 200;

            return new Reply(status, status == 200 ? cached : null, true);
        }

        if (Blocked)
        {
            return new Reply(429, null, false, NotMeasured: true);
        }

        for (var attempt = 0; attempt < 4; attempt++)
        {
            await PaceAsync(cancellationToken);
            var target = url;
            if (crumb)
            {
                var token = await CrumbAsync(cancellationToken);
                if (token is null)
                {
                    return new Reply(0, null, false, NotMeasured: true);
                }

                target += (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "crumb=" + Uri.EscapeDataString(token);
            }

            Requests++;
            try
            {
                using var response = await _http.GetAsync(target, cancellationToken);
                var code = (int)response.StatusCode;
                if (code == 429)
                {
                    Throttled++;
                    if (StopAtFirst429 || ++_consecutive429 >= 3)
                    {
                        Blocked = true;
                        Console.WriteLine("  Yahoo answered 429 three times in a row: stopping this run (what is left is NOT MEASURED; run again later to continue from the cache).");

                        return new Reply(429, null, false, NotMeasured: true);
                    }

                    var pause = TimeSpan.FromSeconds(90 * _consecutive429);
                    Console.WriteLine($"  429 from Yahoo after {Requests} calls: pausing {pause.TotalSeconds:0} s");
                    await Task.Delay(pause, cancellationToken);
                    continue;
                }

                _consecutive429 = 0;
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (code == 401 && crumb && attempt == 0)
                {
                    _crumb = null;
                    continue;
                }

                if (code == 200)
                {
                    await File.WriteAllTextAsync(path, body, new UTF8Encoding(false), cancellationToken);

                    return new Reply(200, body, false);
                }

                if (code is 404 or 400 or 401 or 403)
                {
                    await File.WriteAllTextAsync(path, $"{{\"__status\":{code}}}", cancellationToken);

                    return new Reply(code, null, false);
                }

                // 5xx and the like: not cached, retried.
                await Task.Delay(TimeSpan.FromSeconds(5 * (attempt + 1)), cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5 * (attempt + 1)), cancellationToken);
            }
        }

        return new Reply(0, null, false, NotMeasured: true);
    }

    public void Dispose() => _http.Dispose();

    private async Task PaceAsync(CancellationToken cancellationToken)
    {
        var wait = _last.AddSeconds(_minimumGapSeconds * (0.9 + 0.2 * _random.NextDouble())) - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, cancellationToken);
        }

        _last = DateTime.UtcNow;
    }

    private async Task<string?> CrumbAsync(CancellationToken cancellationToken)
    {
        if (_crumb is not null)
        {
            return _crumb;
        }

        try
        {
            using (await _http.GetAsync("https://fc.yahoo.com/", cancellationToken))
            {
            }

            Requests += 2;
            var text = (await _http.GetStringAsync("https://query1.finance.yahoo.com/v1/test/getcrumb", cancellationToken)).Trim();
            if (text.Length == 0 || text.Contains('<', StringComparison.Ordinal) || text.Contains(' ', StringComparison.Ordinal))
            {
                Console.WriteLine($"  crumb not obtained ({(text.Contains('<', StringComparison.Ordinal) ? "consent wall" : "throttled")}): NOT MEASURED");

                return null;
            }

            return _crumb = text;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            Console.WriteLine("  crumb not obtained (network): NOT MEASURED");

            return null;
        }
    }

    [GeneratedRegex("[^A-Za-z0-9._,-]")]
    private static partial Regex Unsafe();

    [GeneratedRegex(@"__status"":(\d+)")]
    private static partial Regex StatusPattern();
}
