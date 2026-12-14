using System.Text.RegularExpressions;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The slice of the global rank a list shows: <c>global</c>, <c>region:Europe</c>, <c>sector:technology</c>, <c>industry:software</c>, <c>region:US,sector:health</c> (or with an industry) or
/// <c>index:ibex35</c>. Parsed and checked against the regions and the taxonomy, so a scope that reaches a query or a stored row is always one of these.
/// </summary>
public sealed partial record FocusScope
{
    public const string Global = "global";

    private FocusScope()
    {
    }

    public string Text { get; private init; } = Global;

    public HomeRegion? Region { get; private init; }

    public string? Sector { get; private init; }

    public string? Industry { get; private init; }

    public string? Index { get; private init; }

    public bool IsGlobal => Text == Global;

    /// <summary>The scopes whose movements are stored with the run: the global list and each region's. The others are computed from two runs when asked.</summary>
    public bool IsStored => IsGlobal || (Region is not null && Sector is null && Industry is null);

    public static FocusScope ForGlobal { get; } = new();

    public static FocusScope ForRegion(HomeRegion region) => new() { Text = "region:" + region, Region = region };

    public static bool TryParse(string? text, out FocusScope scope)
    {
        scope = ForGlobal;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 80)
        {
            return false;
        }

        if (text == Global)
        {
            return true;
        }

        HomeRegion? region = null;
        string? sector = null, industry = null, index = null;
        foreach (var part in text.Split(','))
        {
            var pair = part.Split(':');
            if (pair.Length != 2)
            {
                return false;
            }

            switch (pair[0])
            {
                case "region" when region is null && Enum.TryParse<HomeRegion>(pair[1], ignoreCase: false, out var r) && Enum.IsDefined(r):
                    region = r;
                    break;
                case "sector" when sector is null && Taxonomy.Current.IsSector(pair[1]):
                    sector = pair[1];
                    break;
                case "industry" when industry is null && Taxonomy.Current.IsIndustry(pair[1]):
                    industry = pair[1];
                    break;
                case "index" when index is null && IndexKey().IsMatch(pair[1]):
                    index = pair[1];
                    break;
                default:
                    return false;
            }
        }

        // An index stands alone; a sector and an industry are not combined (the industry already says its sector).
        if ((index is not null && (region is not null || sector is not null || industry is not null)) || (sector is not null && industry is not null))
        {
            return false;
        }

        scope = new FocusScope
        {
            Text = string.Join(',', new[] { region is null ? null : "region:" + region, sector is null ? null : "sector:" + sector, industry is null ? null : "industry:" + industry, index is null ? null : "index:" + index }.Where(p => p is not null)),
            Region = region,
            Sector = sector,
            Industry = industry,
            Index = index,
        };

        return true;
    }

    public override string ToString() => Text;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,39}$")]
    private static partial Regex IndexKey();
}
