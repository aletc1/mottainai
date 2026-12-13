using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// Deutsche Börse's "All tradable instruments" CSV for Xetra (official, free). The file address changes with each publication (an id and a hash in the path), so it is read from the
/// instruments page (<c>Market:Sources:Xetra:PageUrl</c>) unless <c>CsvUrl</c> pins it. The columns are found by their header names.
/// </summary>
public sealed class XetraInstrumentSource(HttpClient http, IOptions<MarketOptions> options) : IXetraInstrumentSource
{
    public async Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value.Source(MarketSources.Xetra);
        var url = settings.CsvUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            var page = await MarketHttp.SendForTextAsync(http, MarketSources.Xetra, new HttpRequestMessage(HttpMethod.Get, settings.PageUrl), cancellationToken);
            url = FindCsvLink(page, settings.PageUrl!) ?? throw new MarketSourceException(MarketSources.Xetra, "schema-changed");
        }

        return Parse(await MarketHttp.SendForTextAsync(http, MarketSources.Xetra, new HttpRequestMessage(HttpMethod.Get, url), cancellationToken));
    }

    /// <summary>The link of the CSV on the instruments page, made absolute; <c>null</c> when the page no longer has one.</summary>
    public static string? FindCsvLink(string html, string pageUrl)
    {
        var match = System.Text.RegularExpressions.Regex.Match(html, "href=\"([^\"]*allTradableInstruments[^\"]*\\.csv[^\"]*)\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        return match.Success ? new Uri(new Uri(pageUrl), System.Net.WebUtility.HtmlDecode(match.Groups[1].Value)).ToString() : null;
    }

    public static IReadOnlyList<XetraInstrument> Parse(string csv)
    {
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
        var headerIndex = lines.FindIndex(l => Cells(l) is var c && c.Contains("ISIN", StringComparer.OrdinalIgnoreCase) && c.Contains("Mnemonic", StringComparer.OrdinalIgnoreCase));
        if (headerIndex < 0)
        {
            throw new MarketSourceException(MarketSources.Xetra, "schema-changed");
        }

        var header = Cells(lines[headerIndex]);
        int Column(params string[] names) => Array.FindIndex(header, h => names.Contains(h, StringComparer.OrdinalIgnoreCase));
        int isin = Column("ISIN"), mnemonic = Column("Mnemonic"), name = Column("Instrument"), currency = Column("Currency"), type = Column("Instrument Type", "Type");

        var instruments = new List<XetraInstrument>();
        foreach (var line in lines.Skip(headerIndex + 1))
        {
            var cells = Cells(line);
            string? Cell(int index) => index >= 0 && index < cells.Length && cells[index].Length > 0 ? cells[index] : null;
            if (Cell(isin) is { } isinValue && Cell(mnemonic) is { } mnemonicValue)
            {
                instruments.Add(new XetraInstrument(isinValue, mnemonicValue, Cell(name) ?? string.Empty, Cell(currency), Cell(type)));
            }
        }

        return instruments;
    }

    private static string[] Cells(string line) => [.. line.Split(';').Select(c => c.Trim().Trim('"'))];
}
