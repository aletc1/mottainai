using System.Globalization;
using System.Text.Json;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;

namespace Mottainai.Web.Infrastructure.Market.Sources.Sec;

/// <summary>Reads a company's <c>submissions</c> record (its recent filings are parallel arrays) and the SEC's list of tickers (a table with a <c>fields</c> header).</summary>
public static class SecSubmissionsReader
{
    public static SecSubmission Read(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var filings = new List<SecFilingRef>();
            if (root.TryGetProperty("filings", out var f) && f.TryGetProperty("recent", out var recent)
                && Array(recent, "accessionNumber") is { } accessions && Array(recent, "form") is { } forms && Array(recent, "filingDate") is { } filed)
            {
                var report = Array(recent, "reportDate");
                var documents = Array(recent, "primaryDocument");
                for (var i = 0; i < accessions.GetArrayLength() && i < forms.GetArrayLength() && i < filed.GetArrayLength(); i++)
                {
                    if (!DateOnly.TryParseExact(filed[i].GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var filedOn))
                    {
                        continue;
                    }

                    DateOnly? reportDate = report is { } r && i < r.GetArrayLength() && DateOnly.TryParseExact(r[i].GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var rd) ? rd : null;
                    var primary = documents is { } d && i < d.GetArrayLength() && d[i].ValueKind == JsonValueKind.String ? d[i].GetString() : null;
                    filings.Add(new SecFilingRef(accessions[i].GetString()!, forms[i].GetString() ?? string.Empty, filedOn, reportDate, string.IsNullOrEmpty(primary) ? null : primary));
                }
            }

            return new SecSubmission(
                root.TryGetProperty("cik", out var cik) ? (cik.ValueKind == JsonValueKind.String ? cik.GetString()! : cik.ToString()).PadLeft(10, '0') : string.Empty,
                Text(root, "name"),
                Text(root, "sic"),
                Text(root, "entityType"),
                Strings(root, "tickers"),
                Strings(root, "exchanges"),
                filings);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            throw new MarketSourceException(MarketSources.Sec, "schema-changed");
        }
    }

    public static IReadOnlyList<SecTicker> ReadTickers(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var fields = document.RootElement.GetProperty("fields").EnumerateArray().Select(x => x.GetString()).ToList();
            var (cik, name, ticker, exchange) = (fields.IndexOf("cik"), fields.IndexOf("name"), fields.IndexOf("ticker"), fields.IndexOf("exchange"));
            if (cik < 0 || ticker < 0)
            {
                throw new JsonException();
            }

            return [.. document.RootElement.GetProperty("data").EnumerateArray()
                .Select(row => (Cik: row[cik].ToString(), Ticker: row[ticker].GetString(), Name: name >= 0 ? row[name].GetString() : null, Exchange: exchange >= 0 && row[exchange].ValueKind == JsonValueKind.String ? row[exchange].GetString() : null))
                .Where(r => r.Ticker is { Length: > 0 } && r.Cik.Length > 0 && r.Cik.All(char.IsAsciiDigit))
                .Select(r => new SecTicker(r.Cik.PadLeft(10, '0'), r.Name ?? string.Empty, r.Ticker!, r.Exchange))];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new MarketSourceException(MarketSources.Sec, "schema-changed");
        }
    }

    private static JsonElement? Array(JsonElement parent, string name) => parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value : null;

    private static string? Text(JsonElement parent, string name) => parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;

    private static IReadOnlyList<string> Strings(JsonElement parent, string name) =>
        Array(parent, name) is { } array ? [.. array.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)] : [];
}
