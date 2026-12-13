using System.Net.WebSockets;
using System.Text.RegularExpressions;

namespace Mottainai.MarketTools;

/// <summary>
/// Step 0: can Trade Republic's public product-range page (MiFIR transparency) be read without a login and without a bot token? This only OBSERVES: plain requests with
/// no cookie, no credential and no token, and one WebSocket handshake with no message. It never runs the page's challenge script, never forges a token and never speaks the
/// application's own protocol. If the answer is "a token is required", the catalogue is not viable and the decision goes back to a person.
/// </summary>
internal static partial class CatalogueProbe
{
    private static readonly string[] WafHeaders = ["x-amzn-waf-action", "x-amzn-waf-token", "x-amz-cf-id", "server"];

    public static async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36");

        await ProbeAsync(http, "robots.txt", "https://app.traderepublic.com/robots.txt", cancellationToken);
        await ProbeAsync(http, "browse page", "https://app.traderepublic.com/browse/stock", cancellationToken);
        await ProbeAsync(http, "sitemap", "https://app.traderepublic.com/sitemap.xml", cancellationToken);
        await ProbeAsync(http, "api host (plain GET)", "https://api.traderepublic.com/", cancellationToken);
        await ProbeWebSocketAsync(cancellationToken);

        Console.WriteLine();
        Console.WriteLine("Reading: if the page data only arrives over a channel that needs the bot token a browser obtains by running the challenge script,");
        Console.WriteLine("the catalogue is NOT usable under the brief (no circumvention of anti-bot measures). Nothing here was circumvented.");

        return 0;
    }

    private static async Task ProbeAsync(HttpClient http, string label, string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var type = response.Content.Headers.ContentType?.MediaType ?? "-";
            var headers = string.Join(", ", WafHeaders
                .Where(h => response.Headers.Contains(h))
                .Select(h => $"{h}={string.Join('|', response.Headers.GetValues(h))}"));
            var looksLikeRobots = body.Contains("User-agent", StringComparison.OrdinalIgnoreCase);
            var challenge = body.Contains("awswaf", StringComparison.OrdinalIgnoreCase) || response.Headers.Contains("x-amzn-waf-action");
            var isins = IsinPattern().Count(body);
            var location = response.Headers.Location is { } l ? $" location={l.GetLeftPart(UriPartial.Path)}" : string.Empty;

            Console.WriteLine($"{label}: {(int)response.StatusCode} {type}, {body.Length} bytes{location}");
            Console.WriteLine($"    robots-content={looksLikeRobots} waf-challenge-in-page-or-headers={challenge} isin-like-strings-in-body={isins}");
            if (headers.Length > 0)
            {
                Console.WriteLine($"    headers: {headers}");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Console.WriteLine($"{label}: failed ({ex.GetType().Name})");
        }
    }

    // Handshake only: no message is sent, so none of the application's protocol is used.
    private static async Task ProbeWebSocketAsync(CancellationToken cancellationToken)
    {
        using var socket = new ClientWebSocket();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await socket.ConnectAsync(new Uri("wss://api.traderepublic.com/"), timeout.Token);
            Console.WriteLine($"websocket handshake (no token, no message): accepted, state={socket.State}");
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "probe", CancellationToken.None);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            Console.WriteLine($"websocket handshake (no token, no message): refused or failed ({ex.GetType().Name}: {(ex as WebSocketException)?.WebSocketErrorCode})");
        }
    }

    [GeneratedRegex("[A-Z]{2}[A-Z0-9]{9}[0-9]")]
    private static partial Regex IsinPattern();
}
