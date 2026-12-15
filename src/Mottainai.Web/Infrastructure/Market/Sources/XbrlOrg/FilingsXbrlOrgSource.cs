using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Polly.Timeout;

namespace Mottainai.Web.Infrastructure.Market.Sources.XbrlOrg;

/// <summary>
/// filings.xbrl.org (INV-5 part B): the index of European annual reports (JSON:API) and each report's xBRL-JSON. No key and no contact are asked; the lane is paced at two requests a second and only GET is
/// used. The address of a report comes from the register's own index but goes into a path, so only its characters are let through. Nothing in a log or an exception carries a url.
/// </summary>
public sealed partial class FilingsXbrlOrgSource(HttpClient http, IOptions<MarketOptions> options) : IEuropeanFilingsSource
{
    private const int MaxIndexBytes = 24 * 1024 * 1024;

    public async Task<EsefIndexPage> GetIndexAsync(DateTimeOffset? since, int pageSize, CancellationToken cancellationToken)
    {
        var query = new List<string> { $"page%5Bsize%5D={Math.Clamp(pageSize, 1, 1000)}", "sort=date_added", "include=entity" };
        if (since is { } from)
        {
            var filter = $"[{{\"name\":\"date_added\",\"op\":\"ge\",\"val\":\"{from.UtcDateTime:yyyy-MM-dd HH:mm:ss.ffffff}\"}}]";
            query.Add($"filter={Uri.EscapeDataString(filter)}");
        }

        using var body = await GetAsync($"api/filings?{string.Join('&', query)}", MaxIndexBytes, cancellationToken) ?? throw new MarketSourceException(MarketSources.XbrlOrg, "not-found");

        return EsefIndexReader.Read(body.Memory);
    }

    public async Task<EsefReportRead?> ReadReportAsync(string jsonUrl, ConceptMap map, EsefReportRef report, bool withNotes, CancellationToken cancellationToken)
    {
        if (!ReportPath().IsMatch(jsonUrl))
        {
            throw new MarketSourceException(MarketSources.XbrlOrg, "invalid-url");
        }

        using var body = await GetAsync(jsonUrl.TrimStart('/'), options.Value.Esef.MaxReportBytes, cancellationToken);

        return body is null ? null : EsefReportReader.Read(body.Span, map, report, withNotes);
    }

    private async Task<PooledBody?> GetAsync(string relative, int maxBytes, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, relative);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (MarketHttp.CodeFor(response.StatusCode) is { } code)
            {
                throw new MarketSourceException(MarketSources.XbrlOrg, code);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

            return await PooledBody.ReadAsync(stream, response.Content.Headers.ContentLength, maxBytes, MarketSources.XbrlOrg, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new MarketSourceException(MarketSources.XbrlOrg, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MarketSourceException(MarketSources.XbrlOrg, "network");
        }
        catch (TimeoutRejectedException)
        {
            throw new MarketSourceException(MarketSources.XbrlOrg, "timeout");
        }
    }

    /// <summary>The register's own layout: <c>/{LEI}/{date}/ESEF/{country}/{n}/{file}.json</c>, nothing else.</summary>
    [GeneratedRegex(@"^/[A-Za-z0-9._\-]{1,80}(/[A-Za-z0-9._\-]{1,80}){1,6}\.json$", RegexOptions.CultureInvariant)]
    private static partial Regex ReportPath();
}
