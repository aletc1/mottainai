using Polly.Timeout;
using System.Net;
using System.Text.Json;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary>Sending a request and turning anything but a success into a <see cref="MarketSourceException"/> with a technical code.</summary>
public static class MarketHttp
{
    public static string? CodeFor(HttpStatusCode status) => status switch
    {
        _ when (int)status is >= 200 and < 300 => null,
        HttpStatusCode.NotFound => "not-found",
        HttpStatusCode.TooManyRequests => "rate-limited",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "unauthorised",
        _ when (int)status >= 500 => "source-unavailable",
        _ => $"http-{(int)status}",
    };

    public static async Task<string> SendForTextAsync(HttpClient http, string source, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (CodeFor(response.StatusCode) is { } code)
            {
                throw new MarketSourceException(source, code);
            }

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw new MarketSourceException(source, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MarketSourceException(source, "network");
        }
        catch (TimeoutRejectedException)
        {
            // The resilience pipeline's own timeout is not an HttpRequestException: without this it would surface as a 500 and never reach the source's health record.
            throw new MarketSourceException(source, "timeout");
        }
    }

    /// <summary>
    /// Like <see cref="SendForTextAsync"/> but hands the body to <paramref name="consume"/> as it arrives (headers first), so a 44 MB file is never one string. The pipeline's per-attempt
    /// timeout ends with the headers: reading the body is bounded by the caller's token.
    /// </summary>
    public static async Task<T> SendForReaderAsync<T>(HttpClient http, string source, HttpRequestMessage request, Func<TextReader, CancellationToken, Task<T>> consume, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (CodeFor(response.StatusCode) is { } code)
            {
                throw new MarketSourceException(source, code);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream, EncodingOf(response.Content.Headers.ContentType?.CharSet));

            return await consume(reader, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new MarketSourceException(source, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MarketSourceException(source, "network");
        }
        catch (TimeoutRejectedException)
        {
            throw new MarketSourceException(source, "timeout");
        }
    }

    /// <summary>The charset the response declares, as <c>ReadAsStringAsync</c> would honour it; UTF-8 when it is absent or unknown to the runtime.</summary>
    private static System.Text.Encoding EncodingOf(string? charset)
    {
        try
        {
            return charset is { Length: > 0 } ? System.Text.Encoding.GetEncoding(charset.Trim('"')) : System.Text.Encoding.UTF8;
        }
        catch (ArgumentException)
        {
            return System.Text.Encoding.UTF8;
        }
    }

    public static async Task<JsonDocument> SendForJsonAsync(HttpClient http, string source, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var text = await SendForTextAsync(http, source, request, cancellationToken);

        return ParseJson(source, text);
    }

    /// <summary>HTML where JSON was expected is a consent or bot wall; anything else that does not parse means the format changed.</summary>
    public static JsonDocument ParseJson(string source, string text)
    {
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw new MarketSourceException(source, text.AsSpan().TrimStart().StartsWith("<", StringComparison.Ordinal) ? "consent-wall" : "schema-changed");
        }
    }
}
