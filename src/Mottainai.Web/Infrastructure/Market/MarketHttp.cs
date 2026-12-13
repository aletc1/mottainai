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
