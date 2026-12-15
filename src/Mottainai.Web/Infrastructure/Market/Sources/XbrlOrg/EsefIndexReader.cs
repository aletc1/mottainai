using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;

namespace Mottainai.Web.Infrastructure.Market.Sources.XbrlOrg;

/// <summary>
/// Reads a page of the register's JSON:API index (<c>/api/filings?include=entity</c>). A report whose entity has no LEI (the register also holds issuers identified by a national number) is not
/// listed: the application links companies by LEI only. Dates are the register's UTC timestamps; <c>published</c> is a day.
/// </summary>
public static partial class EsefIndexReader
{
    public static EsefIndexPage Read(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var total = root.TryGetProperty("meta", out var meta) && meta.TryGetProperty("count", out var count) && count.TryGetInt32(out var n) ? n : 0;
            var entities = new Dictionary<string, (string Lei, string Name)>(StringComparer.Ordinal);
            if (root.TryGetProperty("included", out var included))
            {
                foreach (var entity in included.EnumerateArray())
                {
                    var attributes = entity.GetProperty("attributes");
                    var id = entity.GetProperty("id").GetString();
                    var lei = Text(attributes, "identifier");
                    if (id is not null && lei is not null && LeiShape().IsMatch(lei))
                    {
                        entities[id] = (lei.ToUpperInvariant(), Text(attributes, "name") ?? string.Empty);
                    }
                }
            }

            var entries = new List<EsefIndexEntry>();
            var (raw, oldest, newest) = (0, (DateTimeOffset?)null, (DateTimeOffset?)null);
            foreach (var item in root.GetProperty("data").EnumerateArray())
            {
                raw++;
                var attributes = item.GetProperty("attributes");
                if (Moment(attributes, "date_added") is { } seenAt)
                {
                    oldest = oldest is null || seenAt < oldest ? seenAt : oldest;
                    newest = newest is null || seenAt > newest ? seenAt : newest;
                }

                var entityId = item.GetProperty("relationships").GetProperty("entity").GetProperty("data").GetProperty("id").GetString();
                if (entityId is null || !entities.TryGetValue(entityId, out var entity)
                    || !DateOnly.TryParseExact(Text(attributes, "period_end"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var periodEnd)
                    || Moment(attributes, "date_added") is not { } added
                    || item.GetProperty("id").GetString() is not { Length: > 0 and <= 20 } reportId)
                {
                    continue;
                }

                entries.Add(new EsefIndexEntry(reportId, entity.Lei, entity.Name.Length > 200 ? entity.Name[..200] : entity.Name, Country(Text(attributes, "country")), periodEnd, added, Moment(attributes, "published"), EsefUrls.OrNull(Text(attributes, "json_url")), EsefUrls.OrNull(Text(attributes, "report_url"))));
            }

            return new EsefIndexPage(entries, total) { RawCount = raw, OldestAddedAt = oldest, NewestAddedAt = newest };
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new MarketSourceException(MarketSources.XbrlOrg, "schema-changed");
        }
    }

    private static string? Country(string? value) => value is { Length: 2 } && value.All(char.IsAsciiLetter) ? value.ToUpperInvariant() : null;

    private static string? Text(JsonElement attributes, string name) => attributes.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? Moment(JsonElement attributes, string name) =>
        Text(attributes, name) is { } text && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var moment) ? new DateTimeOffset(moment, TimeSpan.Zero) : null;

    [GeneratedRegex(@"^[A-Za-z0-9]{18}[0-9]{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex LeiShape();
}
