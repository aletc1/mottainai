using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>What the coverage run found for one sampled stock. Kept in <c>.market-data/yahoo-fundamentals/coverage-results.json</c> (local, git-ignored) for the later parts; the report only aggregates.</summary>
internal sealed class StockResult
{
    public string Isin { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Group { get; set; } = string.Empty;

    public string? Mic { get; set; }

    public string MicOrigin { get; set; } = string.Empty;

    public bool InFrankfurt { get; set; }

    public bool InXetra { get; set; }

    public string? SecurityType { get; set; }

    public string? Symbol { get; set; }

    /// <summary><c>ok</c> once a Yahoo quote came back; otherwise <c>no-mapping</c>, <c>figi-missing</c>, <c>no-home-listing</c>, <c>no-quote</c> or <c>not-measured</c>.</summary>
    public string Status { get; set; } = "not-measured";

    public string? QuoteType { get; set; }

    public string? QuoteCurrency { get; set; }

    public string? FinancialCurrency { get; set; }

    public decimal? MarketCapEur { get; set; }

    /// <summary>In the gate population (cap at or above the threshold) or in the small-cap control group.</summary>
    public string Cohort { get; set; } = string.Empty;

    public bool SeriesFetched { get; set; }

    public Dictionary<string, int> Years { get; set; } = [];

    public string? LatestPeriodEnd { get; set; }

    public string? SeriesCurrency { get; set; }

    public bool SummaryFetched { get; set; }

    public string? Sector { get; set; }

    public string? Industry { get; set; }

    public string? Lei { get; set; }

    public bool Core7With(int years) => YahooFigure.All.Where(f => f.Core).All(f => Years.GetValueOrDefault(f.Name) >= years);

    public static string Path() => System.IO.Path.Combine(ToolHost.DataFolder(), "yahoo-fundamentals", "coverage-results.json");

    public static List<StockResult> Read() => File.Exists(Path()) ? JsonSerializer.Deserialize<List<StockResult>>(File.ReadAllText(Path())) ?? [] : [];

    public static void Write(IEnumerable<StockResult> results) => File.WriteAllText(Path(), JsonSerializer.Serialize(results));
}
