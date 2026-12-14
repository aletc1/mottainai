using System.IO.Compression;
using System.Text.Json;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// GLEIF's ISIN to LEI relationship file: the "latest" record names a zip with one CSV (<c>LEI,ISIN</c>), downloaded to a temporary file (the zip format needs to seek), read line by line, and
/// reduced to the ISINs asked for. A few hundred megabytes of text are never held in memory. Own client, pace and health record; the file is public and free.
/// </summary>
public sealed class GleifIssuerLeiSource(HttpClient http) : IIssuerLeiSource
{
    private const string LatestUrl = "https://mapping.gleif.org/api/v2/isin-lei/latest";

    public async Task<IReadOnlyDictionary<string, string>> GetLeisAsync(IReadOnlySet<string> isins, CancellationToken cancellationToken)
    {
        using var latest = await MarketHttp.SendForJsonAsync(http, MarketSources.Gleif, new HttpRequestMessage(HttpMethod.Get, LatestUrl), cancellationToken);
        var link = latest.RootElement.TryGetProperty("data", out var data) && data.TryGetProperty("attributes", out var attributes) && attributes.TryGetProperty("downloadLink", out var l) && l.ValueKind == JsonValueKind.String
            ? l.GetString()
            : null;
        // The file is GLEIF's own: the link must be HTTPS and on a gleif.org host, whatever the record says.
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !(uri.Host == "gleif.org" || uri.Host.EndsWith(".gleif.org", StringComparison.Ordinal)))
        {
            throw new MarketSourceException(MarketSources.Gleif, "schema-changed");
        }

        var path = Path.Combine(Path.GetTempPath(), $"gleif-{Guid.NewGuid():N}.zip");
        try
        {
            await DownloadAsync(uri, path, cancellationToken);
            await using var file = File.OpenRead(path);
            using var archive = new ZipArchive(file, ZipArchiveMode.Read);
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in archive.Entries.Where(e => e.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)))
            {
                using var reader = new StreamReader(entry.Open());
                await ReadAsync(reader, isins, found, cancellationToken);
            }

            return found;
        }
        catch (InvalidDataException)
        {
            throw new MarketSourceException(MarketSources.Gleif, "schema-changed");
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Reads <c>"LEI","ISIN"</c> rows (a header first) keeping the ISINs asked for. An ISIN with two LEIs keeps the first: the file lists the issuer's own record first.</summary>
    public static async Task ReadAsync(TextReader reader, IReadOnlySet<string> isins, Dictionary<string, string> found, CancellationToken cancellationToken)
    {
        _ = await reader.ReadLineAsync(cancellationToken);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var comma = line.IndexOf(',', StringComparison.Ordinal);
            if (comma < 0)
            {
                continue;
            }

            var lei = line[..comma].Trim('"');
            var isin = line[(comma + 1)..].Trim('"');
            if (lei.Length == 20 && isins.Contains(isin))
            {
                found.TryAdd(isin, lei);
            }
        }
    }

    private async Task DownloadAsync(Uri uri, string path, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (MarketHttp.CodeFor(response.StatusCode) is { } code)
            {
                throw new MarketSourceException(MarketSources.Gleif, code);
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var file = File.Create(path);
            await body.CopyToAsync(file, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new MarketSourceException(MarketSources.Gleif, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MarketSourceException(MarketSources.Gleif, "network");
        }
    }
}
