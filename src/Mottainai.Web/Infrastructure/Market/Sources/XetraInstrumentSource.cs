using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// Deutsche Börse's "All tradable instruments" CSV for Xetra (official, free). The file address changes with each publication, so it is configured
/// (<c>Market:Sources:Xetra:CsvUrl</c>). The columns are found by their header names.
/// </summary>
public sealed class XetraInstrumentSource(HttpClient http, IOptions<MarketOptions> options) : IXetraInstrumentSource
{
    public async Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken)
    {
        var url = options.Value.Source(MarketSources.Xetra).CsvUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new MarketSourceException(MarketSources.Xetra, "not-configured");
        }

        return Parse(await MarketHttp.SendForTextAsync(http, MarketSources.Xetra, new HttpRequestMessage(HttpMethod.Get, url), cancellationToken));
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
