using System.Text.RegularExpressions;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market.Sources;

namespace Mottainai.MarketTools;

/// <summary>Deutsche Börse's "All tradable instruments" CSV for Xetra: the universe of the fallback and the source of the Xetra mnemonics (IBE1, EUNL, SXR8…).</summary>
internal static partial class XetraProbe
{
    private const string Page = "https://www.xetra.com/xetra-en/instruments/instruments";

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var instruments = await LoadAsync(Commands.Option(args, "--url"), cancellationToken);
        Console.WriteLine($"Xetra instruments: {instruments.Count}");
        Console.WriteLine("by instrument type:");
        foreach (var group in instruments.GroupBy(i => i.InstrumentType ?? "(none)").OrderByDescending(g => g.Count()))
        {
            Console.WriteLine($"    {group.Key,-12} {group.Count()}");
        }

        Console.WriteLine($"distinct ISINs: {instruments.Select(i => i.Isin).Distinct().Count()}; distinct mnemonics: {instruments.Select(i => i.Mnemonic).Distinct().Count()}");

        return 0;
    }

    /// <summary>The parsed CSV. The raw file is kept in the data folder and reused for a week, so repeated runs do not hit the site.</summary>
    public static async Task<IReadOnlyList<XetraInstrument>> LoadAsync(string? url, CancellationToken cancellationToken)
    {
        var cache = Path.Combine(ToolHost.DataFolder(), "xetra-instruments.csv");
        if (url is null && File.Exists(cache) && File.GetLastWriteTimeUtc(cache) > DateTime.UtcNow.AddDays(-7))
        {
            return XetraInstrumentSource.Parse(await File.ReadAllTextAsync(cache, cancellationToken));
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36");
        if (url is null)
        {
            var html = await http.GetStringAsync(Page, cancellationToken);
            var match = CsvLink().Match(html);
            url = match.Success ? new Uri(new Uri(Page), System.Net.WebUtility.HtmlDecode(match.Groups[1].Value)).ToString() : throw new InvalidOperationException("The CSV link was not found on the Xetra page: pass --url.");
        }

        var csv = await http.GetStringAsync(url, cancellationToken);
        await File.WriteAllTextAsync(cache, csv, cancellationToken);

        return XetraInstrumentSource.Parse(csv);
    }

    [GeneratedRegex("""href="([^"]*allTradableInstruments[^"]*\.csv[^"]*)""", RegexOptions.IgnoreCase)]
    private static partial Regex CsvLink();
}
