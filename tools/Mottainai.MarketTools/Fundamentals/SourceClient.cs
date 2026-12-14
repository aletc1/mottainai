using System.Diagnostics;
using System.Threading.RateLimiting;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// One source of the spike: GET only, its own pace, and a disk cache under <c>.market-data/fundamentals/&lt;source&gt;/</c>, so that an analysis can be run again without calling the source
/// again (<c>--refresh</c> forces a fetch). It never logs a URL query and never throws for an HTTP failure: the result says what happened.
/// </summary>
internal sealed class SourceClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly TokenBucketRateLimiter _limiter;
    private int _requests;

    public SourceClient(string name, string userAgent, double perSecond, TimeSpan? timeout = null)
    {
        Name = name;
        Folder = Directory.CreateDirectory(Path.Combine(ToolHost.DataFolder(), "fundamentals", name)).FullName;
        _http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = timeout ?? TimeSpan.FromMinutes(10),
        };
        // A contact such as "name <address>" is not a valid product token ('@' is not a token character): fall back to sending the text as it is.
        if (!_http.DefaultRequestHeaders.UserAgent.TryParseAdd(userAgent))
        {
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", userAgent);
        }

        _limiter = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 1,
            TokensPerPeriod = 1,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1 / perSecond),
            QueueLimit = int.MaxValue,
            AutoReplenishment = true,
        });
    }

    public string Name { get; }

    public string Folder { get; }

    /// <summary>Network calls made by this client (cache hits are not counted).</summary>
    public int Requests => Volatile.Read(ref _requests);

    public string CachePath(string cacheName) => Path.Combine(Folder, cacheName);

    public async Task<HeadResult> HeadAsync(string url, CancellationToken cancellationToken)
    {
        using var lease = await _limiter.AcquireAsync(1, cancellationToken);
        Interlocked.Increment(ref _requests);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            return new HeadResult((int)response.StatusCode, response.Content.Headers.ContentLength, response.Headers.AcceptRanges.Contains("bytes"), response.Content.Headers.LastModified?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return new HeadResult(0, null, false, null);
        }
    }

    /// <summary>GET into the cache (streamed to disk, so a large file never sits in memory). A 429 or 5xx is retried a few times, honouring <c>Retry-After</c>.</summary>
    public async Task<FetchResult> GetAsync(string url, string cacheName, bool refresh, CancellationToken cancellationToken, bool allowRedirect = true)
    {
        var path = CachePath(cacheName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!refresh && File.Exists(path) && new FileInfo(path).Length > 0)
        {
            return new FetchResult(path, new FileInfo(path).Length, TimeSpan.Zero, true, 200);
        }

        var stopwatch = Stopwatch.StartNew();
        var status = 0;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var lease = await _limiter.AcquireAsync(1, cancellationToken);
            Interlocked.Increment(ref _requests);
            try
            {
                using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                status = (int)response.StatusCode;
                if (response.IsSuccessStatusCode)
                {
                    var temporary = path + ".part";
                    await using (var file = File.Create(temporary))
                    {
                        await response.Content.CopyToAsync(file, cancellationToken);
                    }

                    File.Move(temporary, path, overwrite: true);

                    return new FetchResult(path, new FileInfo(path).Length, stopwatch.Elapsed, false, status);
                }

                if (status != 429 && status < 500)
                {
                    return new FetchResult(path, 0, stopwatch.Elapsed, false, status);
                }

                var wait = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(Math.Pow(2, attempt + 1));
                await Task.Delay(wait, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                status = 0;
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt + 1)), cancellationToken);
            }
        }

        return new FetchResult(path, 0, stopwatch.Elapsed, false, status);
    }

    public async Task<string?> GetTextAsync(string url, string cacheName, bool refresh, CancellationToken cancellationToken)
    {
        var result = await GetAsync(url, cacheName, refresh, cancellationToken);

        return result.Ok ? await File.ReadAllTextAsync(result.Path, cancellationToken) : null;
    }

    public void Dispose()
    {
        _http.Dispose();
        _limiter.Dispose();
    }
}
