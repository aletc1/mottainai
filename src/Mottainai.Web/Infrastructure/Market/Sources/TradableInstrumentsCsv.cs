using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// What the Xetra and the Frankfurt sources share: Deutsche Börse's "All tradable instruments" files have one layout (two preamble lines, a header row, semicolons) and one publication
/// habit (the file address changes with each publication, so it is read from an instruments page). The Frankfurt file is 44 MB with 56,000 rows, most of them bonds, so it is read line by
/// line and only the rows of interest are kept.
/// </summary>
public static class TradableInstrumentsCsv
{
    private static readonly string[] Types = ["CS", "ETF", "ETC", "ETN"];

    public static async Task<IReadOnlyList<XetraInstrument>> FetchAsync(HttpClient http, string source, IOptions<MarketOptions> options, CancellationToken cancellationToken)
    {
        var settings = options.Value.Source(source);
        var url = settings.CsvUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            var page = await MarketHttp.SendForTextAsync(http, source, new HttpRequestMessage(HttpMethod.Get, settings.PageUrl), cancellationToken);
            url = FindCsvLink(page, settings.PageUrl!) ?? throw new MarketSourceException(source, "schema-changed");
        }

        // The resilience pipeline retries until the headers arrive; a connection lost halfway through the body is not seen by it, so the whole read gets one more try.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await MarketHttp.SendForReaderAsync(http, source, new HttpRequestMessage(HttpMethod.Get, url), (reader, token) => ParseAsync(reader, source, token), cancellationToken);
            }
            catch (MarketSourceException ex) when (ex.Code == "network" && attempt < 2)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
    }

    /// <summary>The link of the CSV on the instruments page, made absolute; <c>null</c> when the page no longer has one.</summary>
    public static string? FindCsvLink(string html, string pageUrl)
    {
        var match = Regex.Match(html, "href=\"([^\"]*allTradableInstruments[^\"]*\\.csv[^\"]*)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        return match.Success ? new Uri(new Uri(pageUrl), System.Net.WebUtility.HtmlDecode(match.Groups[1].Value)).ToString() : null;
    }

    public static IReadOnlyList<XetraInstrument> Parse(string csv, string source)
    {
        var collector = new Collector(source);
        using var reader = new StringReader(csv);
        while (reader.ReadLine() is { } line)
        {
            collector.Add(line);
        }

        return collector.Result();
    }

    public static async Task<IReadOnlyList<XetraInstrument>> ParseAsync(TextReader reader, string source, CancellationToken cancellationToken)
    {
        var collector = new Collector(source);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            collector.Add(line);
        }

        return collector.Result();
    }

    private static string[] Cells(string line) => [.. line.Split(';').Select(c => c.Trim().Trim('"'))];

    /// <summary>Finds the header (by its column names, not positions), then keeps the active stocks and ETPs that have a mnemonic.</summary>
    private sealed class Collector(string source)
    {
        private readonly List<XetraInstrument> _instruments = [];
        private bool _headerSeen;
        private int _isin, _mnemonic, _name, _currency, _type, _status, _primaryMic;

        public void Add(string line)
        {
            if (line.Length == 0)
            {
                return;
            }

            if (!_headerSeen)
            {
                var header = Cells(line);
                if (header.Contains("ISIN", StringComparer.OrdinalIgnoreCase) && header.Contains("Mnemonic", StringComparer.OrdinalIgnoreCase))
                {
                    int Column(params string[] names) => Array.FindIndex(header, h => names.Contains(h, StringComparer.OrdinalIgnoreCase));
                    (_isin, _mnemonic, _name, _currency, _type, _status, _primaryMic) =
                        (Column("ISIN"), Column("Mnemonic"), Column("Instrument"), Column("Currency"), Column("Instrument Type", "Type"), Column("Instrument Status"), Column("Primary Market MIC Code"));
                    _headerSeen = true;
                }

                return;
            }

            var cells = Cells(line);
            string? Cell(int index) => index >= 0 && index < cells.Length && cells[index].Length > 0 ? cells[index] : null;
            // Only stocks and ETPs that trade now: bonds are most of the Frankfurt file, and a row marked Inactive or PendingDeletion is on its way out. A file with no status column has none to skip.
            if (Cell(_type) is not { } type || !Types.Contains(type) || (_status >= 0 && !string.Equals(Cell(_status), "Active", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            if (Cell(_isin) is { } isin && Cell(_mnemonic) is { } mnemonic)
            {
                _instruments.Add(new XetraInstrument(isin, mnemonic, Cell(_name) ?? string.Empty, Cell(_currency), type, Cell(_primaryMic)));
            }
        }

        public List<XetraInstrument> Result() => _headerSeen ? _instruments : throw new MarketSourceException(source, "schema-changed");
    }
}
