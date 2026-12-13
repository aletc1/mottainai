using System.Text.RegularExpressions;

namespace Mottainai.Web.Application.Market;

/// <summary>The shape of an instrument key: an ISIN, or a seed key such as <c>cash-trade-republic</c>. The route constraint and the handlers use the same check.</summary>
public static partial class MarketKeys
{
    public const string PatternText = "^([A-Z]{2}[A-Z0-9]{9}[0-9]|[a-z][a-z0-9-]{1,40})$";

    public static bool IsValid(string? key) => key is not null && Pattern().IsMatch(key);

    [GeneratedRegex(PatternText, RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex Pattern();
}
