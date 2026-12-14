using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>The whole filings.xbrl.org index, downloaded once (1,000 reports a page) and cached; every analysis joins it locally, so the site is not asked again.</summary>
internal static class EsefIndex
{
    public const string Base = "https://filings.xbrl.org";

    public static SourceClient Client(string[] args) => new("xbrl-org", Option(args), 2);

    private static string Option(string[] args) => Commands.Option(args, "--user-agent") ?? "Mottainai-market/1.0 (private family finance app)";

    public static async Task<List<EsefFiling>> LoadAsync(SourceClient client, bool refresh, CancellationToken cancellationToken)
    {
        var filings = new List<EsefFiling>();
        var page = 1;
        var last = 1;
        while (page <= last)
        {
            var url = $"{Base}/api/filings?page%5Bsize%5D=1000&page%5Bnumber%5D={page}&sort=date_added&include=entity";
            var result = await client.GetAsync(url, $"index/filings-{page:D3}.json", refresh, cancellationToken);
            if (!result.Ok)
            {
                Console.Error.WriteLine($"filings.xbrl.org page {page}: not available (HTTP {result.Status}); the index is incomplete.");
                break;
            }

            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(result.Path, cancellationToken));
            var count = document.RootElement.GetProperty("meta").GetProperty("count").GetInt32();
            last = (count + 999) / 1000;
            var entities = document.RootElement.GetProperty("included").EnumerateArray()
                .ToDictionary(e => e.GetProperty("id").GetString()!, e => (Identifier: e.GetProperty("attributes").GetProperty("identifier").GetString() ?? string.Empty, Name: e.GetProperty("attributes").GetProperty("name").GetString() ?? string.Empty));
            foreach (var item in document.RootElement.GetProperty("data").EnumerateArray())
            {
                var attributes = item.GetProperty("attributes");
                var entityId = item.GetProperty("relationships").GetProperty("entity").GetProperty("data").GetProperty("id").GetString()!;
                var (identifier, name) = entities.GetValueOrDefault(entityId);
                if (!DateOnly.TryParse(attributes.GetProperty("period_end").GetString(), CultureInfo.InvariantCulture, out var periodEnd))
                {
                    continue;
                }

                filings.Add(new EsefFiling(
                    item.GetProperty("id").GetString()!,
                    identifier ?? string.Empty,
                    name ?? string.Empty,
                    attributes.TryGetProperty("country", out var c) ? c.GetString() ?? string.Empty : string.Empty,
                    periodEnd,
                    Date(attributes, "date_added"),
                    Date(attributes, "published"),
                    Text(attributes, "json_url"),
                    Text(attributes, "package_url"),
                    Text(attributes, "report_url"),
                    Text(attributes, "fxo_id")));
            }

            page++;
        }

        return filings;
    }

    private static string? Text(JsonElement attributes, string name) => attributes.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTime? Date(JsonElement attributes, string name) =>
        Text(attributes, name) is { } text && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date) ? date : null;
}
