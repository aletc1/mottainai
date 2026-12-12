using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>The outcome of resolving a client id. A failure carries a fixed technical reason (never input), which becomes the error description of the OAuth response.</summary>
public sealed record MetadataResolution(bool Ok, string? Reason = null, bool Transient = false)
{
    public static MetadataResolution Success { get; } = new(true);

    public static MetadataResolution Fail(string reason) => new(false, reason);

    /// <summary>A refusal that says nothing about the client (a budget ran out): it must not be remembered against it.</summary>
    public static MetadataResolution Busy(string reason) => new(false, reason, true);
}

/// <summary>
/// Client ID Metadata Documents (the "published identity" Claude prefers): the client id is an https URL and the document at that URL is the client's
/// registration. The URL is chosen by whoever sends the authorisation request, so the fetch is hostile-input code: host allowlist, a connect step that refuses
/// non-public addresses, no redirects, 5 s, JSON only, 64 KB, per-process budgets on fetches and on new clients, one lock per id (striped), and the first
/// failure reason remembered for 5 minutes so a retry is told the real reason and costs no fetch.
/// </summary>
public sealed class ClientIdMetadataDocumentResolver(
    IServiceScopeFactory scopes,
    IHttpClientFactory httpClients,
    IOptions<McpOptions> options,
    McpUrls urls,
    McpClientBudgets budgets,
    TimeProvider clock)
{
    public const string HttpClientName = "oauth-client-metadata";

    private const int MaxClientIdLength = 2048;
    private const int MaxBodyBytes = 64 * 1024;
    private static readonly TimeSpan MinCache = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxCache = TimeSpan.FromHours(24);
    private static readonly TimeSpan FailureMemory = TimeSpan.FromMinutes(5);
    private const int MaxRememberedFailures = 10_000;

    private readonly ConcurrentDictionary<string, (string Reason, DateTimeOffset Until)> _failures = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim[] _locks = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    /// <summary>A client id that looks like one of ours: an https URL with a path. Anything else is an ordinary (registered) client id.</summary>
    public static bool IsMetadataDocumentClientId(string? clientId) =>
        clientId is { Length: >= 9 and <= MaxClientIdLength }
        && Uri.TryCreate(clientId, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.AbsolutePath.Length > 1 && uri.Fragment.Length == 0 && uri.UserInfo.Length == 0 && !clientId.Contains('#');

    public async Task<MetadataResolution> ResolveAsync(string clientId, CancellationToken cancellationToken)
    {
        if (!IsMetadataDocumentClientId(clientId))
        {
            return MetadataResolution.Fail("invalid-client-id-url");
        }

        var host = new Uri(clientId).Host;
        if (!options.Value.AllowedMetadataHosts.Contains(host, StringComparer.OrdinalIgnoreCase))
        {
            return MetadataResolution.Fail("client-id-host-not-allowed");
        }

        var now = clock.GetUtcNow();
        if (_failures.TryGetValue(clientId, out var remembered) && remembered.Until > now)
        {
            return MetadataResolution.Fail(remembered.Reason);
        }

        var gate = _locks[(uint)StringComparer.Ordinal.GetHashCode(clientId) % (uint)_locks.Length];
        await gate.WaitAsync(cancellationToken);
        try
        {
            var result = await ResolveLockedAsync(clientId, cancellationToken);
            if (result.Ok)
            {
                _failures.TryRemove(clientId, out _);
            }
            else if (!result.Transient)
            {
                // Only what is wrong with the CLIENT is remembered. A budget that ran out says nothing about it, and remembering it would keep Claude out for 5 minutes
                // after anyone else's flood.
                Remember(clientId, result.Reason!);
            }

            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<MetadataResolution> ResolveLockedAsync(string clientId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var existing = await applications.FindByClientIdAsync(clientId, cancellationToken);
        if (existing is not null)
        {
            var properties = await applications.GetPropertiesAsync(existing, cancellationToken);
            if (!McpDynamicClients.IsDynamic(properties))
            {
                return MetadataResolution.Fail("client-id-already-in-use");
            }

            if (McpDynamicClients.ReadTime(properties, McpDynamicClients.MetadataExpiresAtProperty) is { } until && until > clock.GetUtcNow())
            {
                return MetadataResolution.Success;
            }
        }

        var trusted = options.Value.TrustedMetadataClientIds.Contains(clientId, StringComparer.Ordinal);
        if (!trusted && !budgets.Fetches.TryTake())
        {
            return MetadataResolution.Busy("metadata-fetch-budget-exceeded");
        }

        var fetched = await FetchAsync(clientId, cancellationToken);
        if (fetched.Reason is not null)
        {
            return MetadataResolution.Fail(fetched.Reason);
        }

        var now = clock.GetUtcNow();
        var descriptor = McpDynamicClients.Describe(clientId, fetched.Document!, "cimd", urls, now, now + fetched.CacheFor);
        if (existing is null)
        {
            // Spent only now that the document was fetched and found valid: junk URLs on an allowed host cost a fetch, never a place in the new-client budget.
            if (!trusted && !budgets.NewDocumentClients.TryTake())
            {
                return MetadataResolution.Busy("new-client-budget-exceeded");
            }

            await applications.CreateAsync(descriptor, cancellationToken);
        }
        else
        {
            // Keep the original creation time: the prune job measures the client's age from it.
            var created = McpDynamicClients.ReadTime(await applications.GetPropertiesAsync(existing, cancellationToken), McpDynamicClients.CreatedAtProperty);
            if (created is { } at)
            {
                descriptor.Properties[McpDynamicClients.CreatedAtProperty] = JsonSerializer.SerializeToElement(at);
            }

            await applications.UpdateAsync(existing, descriptor, cancellationToken);
        }

        return MetadataResolution.Success;
    }

    private async Task<(McpClientDocument? Document, TimeSpan CacheFor, string? Reason)> FetchAsync(string clientId, CancellationToken cancellationToken)
    {
        try
        {
            using var http = httpClients.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, clientId);
            request.Headers.Accept.ParseAdd("application/json");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            if (response.StatusCode != System.Net.HttpStatusCode.OK)
            {
                return (null, default, "metadata-document-not-ok");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (mediaType is null || !(mediaType == "application/json" || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)))
            {
                return (null, default, "metadata-document-not-json");
            }

            var body = await ReadCappedAsync(response, timeout.Token);
            if (body is null)
            {
                return (null, default, "metadata-document-too-large");
            }

            using var json = JsonDocument.Parse(body);
            if (!McpClientDocuments.TryParse(json.RootElement, requireName: true, out var document, out var error))
            {
                return (null, default, "metadata-document-" + error);
            }

            if (!string.Equals(document!.ClientId, clientId, StringComparison.Ordinal))
            {
                return (null, default, "metadata-document-client-id-mismatch");
            }

            return (document, CacheLifetime(response), null);
        }
        catch (JsonException)
        {
            return (null, default, "metadata-document-invalid-json");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or IOException)
        {
            // Includes the SSRF refusal of the connect step and the timeout. The reason is fixed: nothing about the target is revealed.
            return (null, default, "metadata-document-unreachable");
        }
    }

    private static async Task<byte[]?> ReadCappedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > MaxBodyBytes)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static TimeSpan CacheLifetime(HttpResponseMessage response)
    {
        var control = response.Headers.CacheControl;
        if (control is null)
        {
            return TimeSpan.FromHours(1);
        }

        if (control.NoStore || control.NoCache)
        {
            return MinCache;
        }

        var maxAge = control.MaxAge ?? TimeSpan.FromHours(1);
        return maxAge < MinCache ? MinCache : maxAge > MaxCache ? MaxCache : maxAge;
    }

    private void Remember(string clientId, string reason)
    {
        if (_failures.Count >= MaxRememberedFailures)
        {
            _failures.Clear();
        }

        _failures[clientId] = (reason, clock.GetUtcNow() + FailureMemory);
    }
}
