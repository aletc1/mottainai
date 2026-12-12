using System.Net.Http.Json;
using System.Text.Json;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// A browser for the tests: it keeps cookies by hand (the real session cookie is <c>Secure</c> and the test server is in memory) and adds what the SPA's
/// API client adds to every state-changing request: the Origin, the custom header and the antiforgery token from <c>GET /auth/csrf</c>.
/// </summary>
public sealed class TestBrowser(HttpClient client)
{
    public const string SessionCookie = "__Host-mottainai";
    public const string IntentCookie = "__Host-mottainai-intent";

    private readonly Dictionary<string, string> _cookies = [];

    public IReadOnlyDictionary<string, string> Cookies => _cookies;

    public bool HasSession => _cookies.ContainsKey(SessionCookie);

    /// <summary>Headers added to every request this browser sends (for example the address Front Door would write, so a request has a PSU context).</summary>
    public Dictionary<string, string> ExtraHeaders { get; } = [];

    public void SetCookie(string name, string value) => _cookies[name] = value;

    public void ClearCookie(string name) => _cookies.Remove(name);

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(new HttpRequestMessage(HttpMethod.Get, path));

    public async Task<HttpResponseMessage> PostAsync(string path, object? body = null) => await SendUnsafeAsync(HttpMethod.Post, path, body);

    public async Task<HttpResponseMessage> PutAsync(string path, object? body = null) => await SendUnsafeAsync(HttpMethod.Put, path, body);

    public async Task<HttpResponseMessage> DeleteAsync(string path) => await SendUnsafeAsync(HttpMethod.Delete, path, null);

    /// <summary>The request exactly as given, with only the cookies added: for tests that leave a protection out on purpose.</summary>
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        if (_cookies.Count > 0)
        {
            request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}")));
        }

        foreach (var (name, value) in ExtraHeaders)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        var response = await client.SendAsync(request);
        Absorb(response.Headers.TryGetValues("Set-Cookie", out var setCookies) ? setCookies : []);

        return response;
    }

    public async Task<string> FetchCsrfTokenAsync()
    {
        var response = await GetAsync("/auth/csrf");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    public void Absorb(IEnumerable<string> setCookieHeaders)
    {
        foreach (var header in setCookieHeaders)
        {
            var parts = header.Split(';', StringSplitOptions.TrimEntries);
            var pair = parts[0].Split('=', 2);
            var expired = parts.Any(p => p.StartsWith("expires=", StringComparison.OrdinalIgnoreCase) && DateTimeOffset.TryParse(p[8..], out var at) && at < DateTimeOffset.UtcNow);
            if (pair.Length == 2 && pair[1].Length > 0 && !expired)
            {
                _cookies[pair[0]] = pair[1];
            }
            else
            {
                _cookies.Remove(pair[0]);
            }
        }
    }

    /// <summary>A file upload (multipart), with the same protections as every other state-changing request.</summary>
    public async Task<HttpResponseMessage> PostFileAsync(string path, string field, string fileName, byte[] content)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), field, fileName } };

        return await SendUnsafeAsync(HttpMethod.Post, path, form);
    }

    private async Task<HttpResponseMessage> SendUnsafeAsync(HttpMethod method, string path, object? body) =>
        await SendUnsafeAsync(method, path, body is null ? null : JsonContent.Create(body));

    private async Task<HttpResponseMessage> SendUnsafeAsync(HttpMethod method, string path, HttpContent? content)
    {
        var token = await FetchCsrfTokenAsync();
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.TryAddWithoutValidation("Origin", AuthTestHost.Origin);
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
        request.Headers.TryAddWithoutValidation("X-Mottainai-Request", "1");
        request.Headers.TryAddWithoutValidation("X-XSRF-TOKEN", token);

        return await SendAsync(request);
    }
}
