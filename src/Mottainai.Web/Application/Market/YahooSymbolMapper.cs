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
        ["JT"] = ".T", ["HK"] = ".HK", ["AT"] = ".AX", ["CT"] = ".TO", ["SP"] = ".SI", ["NZ"] = ".NZ", ["KS"] = ".KS",
        // Growth segments and other markets of INV-4's home-market table (the same exchange codes as HomeMarkets).
        ["GS"] = ".SG", ["GM"] = ".MU", ["GD"] = ".DU", ["GB"] = ".BE", ["GH"] = ".HM", ["GI"] = ".HA", ["SF"] = ".ST", ["FF"] = ".HE", ["DF"] = ".CO", ["CV"] = ".V", ["CN"] = ".CN", ["NE"] = ".NE", ["KQ"] = ".KQ", ["GF"] = ".F", ["GA"] = ".AT", ["PW"] = ".WA", ["CP"] = ".PR", ["HB"] = ".BD",
        ["TT"] = ".TW", ["CG"] = ".SS", ["CS"] = ".SZ", ["TB"] = ".BK", ["MK"] = ".KL", ["IJ"] = ".JK", ["IB"] = ".BO", ["IS"] = ".NS", ["SJ"] = ".JO", ["IT"] = ".TA", ["BS"] = ".SA", ["MM"] = ".MX", ["TI"] = ".IS",
        ["UF"] = string.Empty, ["UB"] = string.Empty, ["UV"] = string.Empty, ["PQ"] = string.Empty, ["UU"] = string.Empty, ["UD"] = string.Empty,
        ["US"] = string.Empty, ["UN"] = string.Empty, ["UW"] = string.Empty, ["UQ"] = string.Empty, ["UA"] = string.Empty, ["UP"] = string.Empty, ["UR"] = string.Empty,
    };

    public static string? ToYahoo(string? ticker, string? exchCode)
    {
        if (string.IsNullOrWhiteSpace(ticker) || exchCode is null || !Suffixes.TryGetValue(exchCode, out var suffix))
        {
            return null;
        }

        // FIGI writes share classes as BRK/B; Yahoo as BRK-B.
        var symbol = ticker.Trim().Replace('/', '-').Replace(' ', '-').ToUpperInvariant();

        // Hong Kong numbers are four digits on Yahoo: FIGI's 700 is 0700.HK.
        return (string.Equals(exchCode, "HK", StringComparison.OrdinalIgnoreCase) && symbol.Length < 4 && symbol.All(char.IsAsciiDigit) ? symbol.PadLeft(4, '0') : symbol) + suffix;
    }

    /// <summary>
    /// The venue whose hours decide when a Yahoo symbol is refreshed: from its suffix (<c>.MC</c> is BME), futures are COMEX, a crypto pair is CRYPTO, and a symbol with no suffix is a US
    /// listing (NYSE and Nasdaq share their hours). Indices (<c>^…</c>) and exchanges with no venue configured have none: the curated seed names an index's venue.
    /// </summary>
    public static string? VenueOf(string symbol) => symbol switch
    {
        _ when symbol.StartsWith('^') => null,
        _ when symbol.EndsWith("=F", StringComparison.OrdinalIgnoreCase) => "COMEX",
        _ when symbol.EndsWith("-EUR", StringComparison.OrdinalIgnoreCase) || symbol.EndsWith("-USD", StringComparison.OrdinalIgnoreCase) => "CRYPTO",
        _ when symbol.EndsWith(".MC", StringComparison.OrdinalIgnoreCase) => "BME",
        _ when symbol.EndsWith(".DE", StringComparison.OrdinalIgnoreCase) => "XETR",
        _ when symbol.EndsWith(".PA", StringComparison.OrdinalIgnoreCase) => "XPAR",
        _ when symbol.EndsWith(".AS", StringComparison.OrdinalIgnoreCase) => "XAMS",
        _ when symbol.EndsWith(".L", StringComparison.OrdinalIgnoreCase) => "XLON",
        _ when symbol.EndsWith(".MI", StringComparison.OrdinalIgnoreCase) => "XMIL",
        _ when symbol.EndsWith(".SW", StringComparison.OrdinalIgnoreCase) => "XSWX",
        _ when symbol.Contains('.', StringComparison.Ordinal) => null,
        _ => "XNYS",
    };

    /// <summary>The exchange where an ISIN's own market is: the one its country prefix points to; Xetra for the Irish and Luxembourg funds and anything else. A company incorporated elsewhere than where it is listed (a Cayman company on the Hong Kong exchange) is still looked for on its German line first.</summary>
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
        "JP" => "JT",
        "HK" => "HK",
        "AU" => "AT",
        "CA" => "CT",
        "SG" => "SP",
        "NZ" => "NZ",
        "KR" => "KS",
        _ => "GY",
    };

    /// <summary>
    /// The Yahoo symbols to try for an ISIN, best first: its home market (the one Börse Frankfurt states when <paramref name="homeMarket"/> is given, else the ISIN's country), then Xetra,
    /// then every other exchange Yahoo covers (without repeats). A caller that gets "not found" for the first tries the next and remembers the one that worked: OpenFIGI lists venues whose
    /// Yahoo symbol does not exist.
    /// </summary>
    public static IReadOnlyList<string> Candidates(IReadOnlyList<FigiListing> listings, string isin, HomeMarket? homeMarket = null)
    {
        var home = HomeExchange(isin);
        var usable = listings.Where(l => ToYahoo(l.Ticker, l.ExchCode) is not null).ToList();
        bool IsHome(FigiListing l) => homeMarket is not null
            ? homeMarket.ExchCodes.Contains(l.ExchCode!, StringComparer.OrdinalIgnoreCase)
            : string.Equals(l.ExchCode, home, StringComparison.OrdinalIgnoreCase) || (home == "US" && Suffixes[l.ExchCode!].Length == 0);
        int Rank(FigiListing l) => IsHome(l) ? 0
            : string.Equals(l.ExchCode, "GY", StringComparison.OrdinalIgnoreCase) ? 1
            : 2;

        return [.. usable.OrderBy(Rank).Select(l => ToYahoo(l.Ticker, l.ExchCode)!).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The first candidate: the listing to price an ISIN with.</summary>
    public static FigiListing? Pick(IReadOnlyList<FigiListing> listings, string isin, HomeMarket? homeMarket = null) =>
        Candidates(listings, isin, homeMarket) is [var first, ..] ? listings.First(l => string.Equals(ToYahoo(l.Ticker, l.ExchCode), first, StringComparison.OrdinalIgnoreCase)) : null;
}
