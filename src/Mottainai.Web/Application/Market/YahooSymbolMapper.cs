namespace Mottainai.Web.Application.Market;

/// <summary>
/// Turns what OpenFIGI says about an ISIN (ticker and exchange code) into a Yahoo Finance symbol. A curated or manual symbol always wins over this (INV-1: the
/// curated seed and the overrides in /admin).
/// </summary>
public static class YahooSymbolMapper
{
    // OpenFIGI exchange code -> Yahoo suffix. US listings have none.
    private static readonly Dictionary<string, string> Suffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SM"] = ".MC", ["GY"] = ".DE", ["GR"] = ".DE", ["FP"] = ".PA", ["NA"] = ".AS", ["LN"] = ".L", ["IM"] = ".MI", ["SW"] = ".SW",
        ["BB"] = ".BR", ["PL"] = ".LS", ["AV"] = ".VI", ["FH"] = ".HE", ["SS"] = ".ST", ["DC"] = ".CO", ["NO"] = ".OL", ["ID"] = ".IR",
        ["US"] = string.Empty, ["UN"] = string.Empty, ["UW"] = string.Empty, ["UQ"] = string.Empty, ["UA"] = string.Empty, ["UP"] = string.Empty, ["UR"] = string.Empty,
    };

    public static string? ToYahoo(string? ticker, string? exchCode)
    {
        if (string.IsNullOrWhiteSpace(ticker) || exchCode is null || !Suffixes.TryGetValue(exchCode, out var suffix))
        {
            return null;
        }

        // FIGI writes share classes as BRK/B; Yahoo as BRK-B.
        return ticker.Trim().Replace('/', '-').Replace(' ', '-').ToUpperInvariant() + suffix;
    }

    /// <summary>The exchange where an ISIN's own market is: the one its country prefix points to; Xetra for the Irish and Luxembourg funds and anything else.</summary>
    public static string HomeExchange(string isin) => isin.Length < 2 ? "GY" : isin[..2].ToUpperInvariant() switch
    {
        "ES" => "SM",
        "FR" => "FP",
        "NL" => "NA",
        "GB" => "LN",
        "IT" => "IM",
        "CH" => "SW",
        "BE" => "BB",
        "PT" => "PL",
        "AT" => "AV",
        "FI" => "FH",
        "SE" => "SS",
        "DK" => "DC",
        "NO" => "NO",
        "US" => "US",
        _ => "GY",
    };

    /// <summary>
    /// The Yahoo symbols to try for an ISIN, best first: its home market, then Xetra, then every other exchange Yahoo covers (without repeats). A caller that gets "not found" for the first
    /// tries the next and remembers the one that worked: OpenFIGI lists venues whose Yahoo symbol does not exist.
    /// </summary>
    public static IReadOnlyList<string> Candidates(IReadOnlyList<FigiListing> listings, string isin)
    {
        var home = HomeExchange(isin);
        var usable = listings.Where(l => ToYahoo(l.Ticker, l.ExchCode) is not null).ToList();
        int Rank(FigiListing l) => string.Equals(l.ExchCode, home, StringComparison.OrdinalIgnoreCase) ? 0
            : home == "US" && Suffixes[l.ExchCode!].Length == 0 ? 0
            : string.Equals(l.ExchCode, "GY", StringComparison.OrdinalIgnoreCase) ? 1
            : 2;

        return [.. usable.OrderBy(Rank).Select(l => ToYahoo(l.Ticker, l.ExchCode)!).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The first candidate: the listing to price an ISIN with.</summary>
    public static FigiListing? Pick(IReadOnlyList<FigiListing> listings, string isin) =>
        Candidates(listings, isin) is [var first, ..] ? listings.First(l => string.Equals(ToYahoo(l.Ticker, l.ExchCode), first, StringComparison.OrdinalIgnoreCase)) : null;
}
