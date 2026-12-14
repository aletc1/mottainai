namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// The draft MIC table of INV-4 (the brief's list, plus the OpenFIGI exchange codes that identify the home listing): the market group the report is split by, the OpenFIGI codes of its
/// listings and the Yahoo suffix. Each row is a claim the probe checks: a symbol that Yahoo does not know shows up as "no quote".
/// </summary>
internal static class HomeMics
{
    private static readonly string[] UsCodes = ["US", "UN", "UW", "UQ", "UR", "UA", "UP", "UV", "UF", "UB"];

    private static readonly string[] UsOtcCodes = ["UV", "PQ", "UU", "UD", "US"];

    private static readonly Dictionary<string, MicInfo> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["XNYS"] = new("NYSE", UsCodes, string.Empty), ["XASE"] = new("NYSE", UsCodes, string.Empty), ["ARCX"] = new("NYSE", UsCodes, string.Empty), ["BATS"] = new("NYSE", UsCodes, string.Empty),
        ["XNAS"] = new("Nasdaq", UsCodes, string.Empty), ["XNMS"] = new("Nasdaq", UsCodes, string.Empty), ["XNGS"] = new("Nasdaq", UsCodes, string.Empty), ["XNCM"] = new("Nasdaq", UsCodes, string.Empty),
        ["XETR"] = new("Germany", ["GY", "GR"], ".DE"), ["XFRA"] = new("Germany", ["GF", "GY", "GR"], ".F"), ["XSTU"] = new("Germany", ["GS", "GY"], ".SG"), ["XMUN"] = new("Germany", ["GM", "GY"], ".MU"),
        ["XDUS"] = new("Germany", ["GD", "GY"], ".DU"), ["XHAM"] = new("Germany", ["GH", "GY"], ".HM"), ["XBER"] = new("Germany", ["GB", "GY"], ".BE"), ["XHAN"] = new("Germany", ["GI", "GY"], ".HA"),
        ["XPAR"] = new("France", ["FP"], ".PA"), ["XMAD"] = new("Spain", ["SM"], ".MC"), ["XLON"] = new("UK", ["LN"], ".L"), ["XSWX"] = new("Switzerland", ["SW"], ".SW"),
        ["XAMS"] = new("Netherlands", ["NA"], ".AS"), ["XMIL"] = new("Italy", ["IM"], ".MI"),
        ["XSTO"] = new("Nordics", ["SS", "SF"], ".ST"), ["XCSE"] = new("Nordics", ["DC", "DF"], ".CO"), ["XHEL"] = new("Nordics", ["FH", "FF"], ".HE"), ["XOSL"] = new("Nordics", ["NO"], ".OL"),
        ["XSAT"] = new("Nordics", ["SF"], ".ST"), ["FNSE"] = new("Nordics", ["SF"], ".ST"), ["FNFI"] = new("Nordics", ["FF"], ".HE"), ["FNDK"] = new("Nordics", ["DF"], ".CO"),
        ["XWBO"] = new("OtherEurope", ["AV"], ".VI"), ["XBRU"] = new("OtherEurope", ["BB"], ".BR"), ["XLIS"] = new("OtherEurope", ["PL"], ".LS"), ["XDUB"] = new("OtherEurope", ["ID"], ".IR"),
        ["XATH"] = new("OtherEurope", ["GA"], ".AT"), ["ASEX"] = new("OtherEurope", ["GA"], ".AT"), ["XWAR"] = new("OtherEurope", ["PW"], ".WA"), ["XPRA"] = new("OtherEurope", ["CP"], ".PR"), ["XBUD"] = new("OtherEurope", ["HB"], ".BD"),
        ["ALXB"] = new("OtherEurope", ["BB"], ".BR"), ["ALXL"] = new("OtherEurope", ["PL"], ".LS"), ["ALXP"] = new("France", ["FP"], ".PA"), ["AIMX"] = new("UK", ["LN"], ".L"), ["BMEX"] = new("Spain", ["SM"], ".MC"), ["GROW"] = new("Spain", ["SM"], ".MC"),
        ["XTKS"] = new("Tokyo", ["JT"], ".T"), ["XHKG"] = new("HongKong", ["HK"], ".HK"), ["XASX"] = new("Sydney", ["AT"], ".AX"),
        ["XTSE"] = new("Toronto", ["CT"], ".TO"), ["XTSX"] = new("TSXVenture", ["CV"], ".V"), ["XCNQ"] = new("TSXVenture", ["CN"], ".CN"), ["NEOE"] = new("TSXVenture", ["NE"], ".NE"),
        ["PINL"] = new("USOTC", UsOtcCodes, string.Empty), ["OTCQ"] = new("USOTC", UsOtcCodes, string.Empty), ["OTCB"] = new("USOTC", UsOtcCodes, string.Empty), ["OTCM"] = new("USOTC", UsOtcCodes, string.Empty), ["OTCN"] = new("USOTC", UsOtcCodes, string.Empty),
        ["XIDX"] = new("Other", ["IJ"], ".JK"),
        ["XKRX"] = new("Korea", ["KS"], ".KS"), ["XKOS"] = new("Korea", ["KQ"], ".KQ"), ["XSES"] = new("Singapore", ["SP"], ".SI"),
        ["XNZE"] = new("Other", ["NZ"], ".NZ"), ["XJSE"] = new("Other", ["SJ"], ".JO"), ["XTAI"] = new("Other", ["TT"], ".TW"),
        ["XSHG"] = new("Other", ["CG"], ".SS"), ["XSHE"] = new("Other", ["CS"], ".SZ"), ["XBKK"] = new("Other", ["TB"], ".BK"), ["XKLS"] = new("Other", ["MK"], ".KL"),
        ["XTAE"] = new("Other", ["IT"], ".TA"), ["XBSP"] = new("Other", ["BS"], ".SA"), ["XMEX"] = new("Other", ["MM"], ".MX"), ["XIST"] = new("Other", ["TI"], ".IS"),
        ["XBOM"] = new("Other", ["IB"], ".BO"), ["XNSE"] = new("Other", ["IS"], ".NS"),
    };

    public static readonly string[] Groups = ["NYSE", "Nasdaq", "Germany", "France", "Spain", "UK", "Switzerland", "Netherlands", "Italy", "Nordics", "OtherEurope", "Tokyo", "HongKong", "Sydney", "Toronto", "TSXVenture", "Korea", "Singapore", "USOTC", "Other"];

    public static MicInfo? Info(string? mic) => mic is not null && Table.TryGetValue(mic, out var info) ? info : null;

    public static string GroupOf(string? mic) => Info(mic)?.Group ?? "Other";

    /// <summary>The market a stock with no Frankfurt row would be assumed to live on: its ISIN country's main exchange. Marked as such in the report.</summary>
    public static string? MicFromIsin(string isin) => isin[..2].ToUpperInvariant() switch
    {
        "US" => "XNYS", "DE" => "XETR", "FR" => "XPAR", "ES" => "XMAD", "GB" => "XLON", "CH" => "XSWX", "NL" => "XAMS", "IT" => "XMIL", "SE" => "XSTO", "DK" => "XCSE", "FI" => "XHEL",
        "NO" => "XOSL", "AT" => "XWBO", "BE" => "XBRU", "PT" => "XLIS", "IE" => "XDUB", "JP" => "XTKS", "HK" => "XHKG", "AU" => "XASX", "CA" => "XTSE", "KR" => "XKRX", "SG" => "XSES", "NZ" => "XNZE",
        _ => null,
    };

    /// <summary>The Yahoo symbol of a ticker on a market: FIGI writes share classes as <c>BRK/B</c>, Yahoo as <c>BRK-B</c>; Hong Kong numbers have four digits.</summary>
    public static string Symbol(string ticker, string mic)
    {
        var info = Info(mic)!;
        var symbol = ticker.Trim().Replace('/', '-').Replace(' ', '-').ToUpperInvariant();
        if (info.Suffix == ".HK" && symbol.Length < 4 && symbol.All(char.IsAsciiDigit))
        {
            symbol = symbol.PadLeft(4, '0');
        }

        return symbol + info.Suffix;
    }
}

internal sealed record MicInfo(string Group, string[] ExchCodes, string Suffix);
