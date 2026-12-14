using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// The home-market table of INV-4: market identifier code → region, OpenFIGI exchange codes and Yahoo suffix. The defaults come from what INV-4's step 0 measured (OpenFIGI had a listing on the
/// home exchange for 99 to 100 % of the stocks of every mapped market); <c>Market:HomeMarkets</c> overrides or adds a row without a release. A MIC the table does not know has no region: it is
/// <see cref="HomeRegion.Other"/> once a Frankfurt row states it, never a guess.
/// </summary>
public static class HomeMarkets
{
    private static readonly string[] Us = ["US", "UN", "UW", "UQ", "UR", "UA", "UP", "UV", "UF", "UB"];
    private static readonly string[] UsOtc = ["UV", "PQ", "UU", "UD", "US"];

    private static HomeMarket M(string mic, HomeRegion region, string[] codes, string suffix) => new(mic, region, codes, suffix);

    public static IReadOnlyDictionary<string, HomeMarket> Defaults() => new[]
    {
        M("XNYS", HomeRegion.US, Us, string.Empty), M("XASE", HomeRegion.US, Us, string.Empty), M("ARCX", HomeRegion.US, Us, string.Empty), M("BATS", HomeRegion.US, Us, string.Empty),
        M("XNAS", HomeRegion.US, Us, string.Empty), M("XNMS", HomeRegion.US, Us, string.Empty), M("XNGS", HomeRegion.US, Us, string.Empty), M("XNCM", HomeRegion.US, Us, string.Empty),
        M("PINL", HomeRegion.US, UsOtc, string.Empty), M("OTCQ", HomeRegion.US, UsOtc, string.Empty), M("OTCB", HomeRegion.US, UsOtc, string.Empty), M("OTCM", HomeRegion.US, UsOtc, string.Empty), M("OTCN", HomeRegion.US, UsOtc, string.Empty),

        M("XETR", HomeRegion.Europe, ["GY", "GR"], ".DE"), M("XFRA", HomeRegion.Europe, ["GF", "GY", "GR"], ".F"), M("XSTU", HomeRegion.Europe, ["GS", "GY"], ".SG"), M("XMUN", HomeRegion.Europe, ["GM", "GY"], ".MU"),
        M("XDUS", HomeRegion.Europe, ["GD", "GY"], ".DU"), M("XHAM", HomeRegion.Europe, ["GH", "GY"], ".HM"), M("XBER", HomeRegion.Europe, ["GB", "GY"], ".BE"), M("XHAN", HomeRegion.Europe, ["GI", "GY"], ".HA"),
        M("XPAR", HomeRegion.Europe, ["FP"], ".PA"), M("ALXP", HomeRegion.Europe, ["FP"], ".PA"), M("XMAD", HomeRegion.Europe, ["SM"], ".MC"), M("BMEX", HomeRegion.Europe, ["SM"], ".MC"), M("GROW", HomeRegion.Europe, ["SM"], ".MC"),
        M("XLON", HomeRegion.Europe, ["LN"], ".L"), M("AIMX", HomeRegion.Europe, ["LN"], ".L"), M("XSWX", HomeRegion.Europe, ["SW"], ".SW"), M("XAMS", HomeRegion.Europe, ["NA"], ".AS"), M("XMIL", HomeRegion.Europe, ["IM"], ".MI"),
        M("XSTO", HomeRegion.Europe, ["SS", "SF"], ".ST"), M("XSAT", HomeRegion.Europe, ["SF"], ".ST"), M("FNSE", HomeRegion.Europe, ["SF"], ".ST"),
        M("XCSE", HomeRegion.Europe, ["DC", "DF"], ".CO"), M("FNDK", HomeRegion.Europe, ["DF"], ".CO"),
        M("XHEL", HomeRegion.Europe, ["FH", "FF"], ".HE"), M("FNFI", HomeRegion.Europe, ["FF"], ".HE"), M("XOSL", HomeRegion.Europe, ["NO"], ".OL"),
        M("XWBO", HomeRegion.Europe, ["AV"], ".VI"), M("XBRU", HomeRegion.Europe, ["BB"], ".BR"), M("ALXB", HomeRegion.Europe, ["BB"], ".BR"), M("XLIS", HomeRegion.Europe, ["PL"], ".LS"), M("ALXL", HomeRegion.Europe, ["PL"], ".LS"),
        M("XDUB", HomeRegion.Europe, ["ID"], ".IR"), M("XATH", HomeRegion.Europe, ["GA"], ".AT"), M("ASEX", HomeRegion.Europe, ["GA"], ".AT"), M("XWAR", HomeRegion.Europe, ["PW"], ".WA"), M("XPRA", HomeRegion.Europe, ["CP"], ".PR"), M("XBUD", HomeRegion.Europe, ["HB"], ".BD"),

        M("XTKS", HomeRegion.Japan, ["JT"], ".T"),
        M("XHKG", HomeRegion.AsiaPacific, ["HK"], ".HK"), M("XASX", HomeRegion.AsiaPacific, ["AT"], ".AX"), M("XKRX", HomeRegion.AsiaPacific, ["KS"], ".KS"), M("XKOS", HomeRegion.AsiaPacific, ["KQ"], ".KQ"),
        M("XSES", HomeRegion.AsiaPacific, ["SP"], ".SI"), M("XNZE", HomeRegion.AsiaPacific, ["NZ"], ".NZ"), M("XTAI", HomeRegion.AsiaPacific, ["TT"], ".TW"), M("XSHG", HomeRegion.AsiaPacific, ["CG"], ".SS"),
        M("XSHE", HomeRegion.AsiaPacific, ["CS"], ".SZ"), M("XBKK", HomeRegion.AsiaPacific, ["TB"], ".BK"), M("XKLS", HomeRegion.AsiaPacific, ["MK"], ".KL"), M("XIDX", HomeRegion.AsiaPacific, ["IJ"], ".JK"),
        M("XBOM", HomeRegion.AsiaPacific, ["IB"], ".BO"), M("XNSE", HomeRegion.AsiaPacific, ["IS"], ".NS"),
        M("XTSE", HomeRegion.Canada, ["CT"], ".TO"), M("XTSX", HomeRegion.Canada, ["CV"], ".V"), M("XCNQ", HomeRegion.Canada, ["CN"], ".CN"), M("NEOE", HomeRegion.Canada, ["NE"], ".NE"),
        M("XJSE", HomeRegion.Other, ["SJ"], ".JO"), M("XTAE", HomeRegion.Other, ["IT"], ".TA"), M("XBSP", HomeRegion.Other, ["BS"], ".SA"), M("XMEX", HomeRegion.Other, ["MM"], ".MX"), M("XIST", HomeRegion.Other, ["TI"], ".IS"),
    }.ToDictionary(m => m.Mic, StringComparer.OrdinalIgnoreCase);

    /// <summary>The region of a MIC: the table's, or <see cref="HomeRegion.Other"/> for a market it does not know. Null only when there is no MIC.</summary>
    public static HomeRegion? RegionOf(string? mic, IReadOnlyDictionary<string, HomeMarket> table) =>
        string.IsNullOrWhiteSpace(mic) ? null : table.TryGetValue(mic, out var market) ? market.Region : HomeRegion.Other;

    /// <summary>The main exchange of an ISIN's country: the last resort for a stock no Frankfurt row places (marked <see cref="HomeMicOrigin.IsinPrefix"/>).</summary>
    public static string? MicFromIsin(string? isin) => isin is { Length: >= 2 } ? isin[..2].ToUpperInvariant() switch
    {
        "US" => "XNYS", "DE" => "XETR", "FR" => "XPAR", "ES" => "XMAD", "GB" => "XLON", "CH" => "XSWX", "NL" => "XAMS", "IT" => "XMIL", "SE" => "XSTO", "DK" => "XCSE", "FI" => "XHEL",
        "NO" => "XOSL", "AT" => "XWBO", "BE" => "XBRU", "PT" => "XLIS", "IE" => "XDUB", "JP" => "XTKS", "HK" => "XHKG", "AU" => "XASX", "CA" => "XTSE", "KR" => "XKRX", "SG" => "XSES", "NZ" => "XNZE",
        _ => null,
    } : null;
}
