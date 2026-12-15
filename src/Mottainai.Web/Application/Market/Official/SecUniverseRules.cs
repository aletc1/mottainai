using System.Text.RegularExpressions;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// Which of the SEC's registrants are in the universe (INV-3 section 5): listed on a US exchange, an operating company with an annual report (10-K, 20-F or 40-F) filed in the last 18 months, and a
/// common listing (not a preferred share, warrant, unit or right; not a fund, trust or blank-check company). Banks, insurers, other financials and REITs are in the universe and are classified by
/// SIC, so the funnel excludes them from the taxonomy's flag rather than from here.
/// </summary>
public static partial class SecUniverseRules
{
    public const int RecentAnnualMonths = 18;

    private static readonly string[] Exchanges = ["Nasdaq", "NYSE", "CBOE"];
    private static readonly string[] FundForms = ["N-CSR", "N-CSRS", "N-PORT", "497", "485BPOS", "497K", "N-CEN", "24F-2NT"];
    private static readonly string[] PeriodicForms = ["10-K", "10-Q", "20-F", "40-F", "10-K/A", "10-Q/A", "20-F/A", "40-F/A", "10-KT"];

    public static bool IsUsExchange(string? exchange) => exchange is not null && Exchanges.Contains(exchange, StringComparer.OrdinalIgnoreCase);

    public static bool IsPeriodicForm(string form) => PeriodicForms.Contains(form.Trim(), StringComparer.OrdinalIgnoreCase);

    public static bool IsFundForm(string form) => FundForms.Contains(form.Trim(), StringComparer.OrdinalIgnoreCase);

    public static bool HasRecentAnnualReport(DateOnly? lastAnnualFiledOn, DateOnly today) => lastAnnualFiledOn is { } filed && filed >= today.AddMonths(-RecentAnnualMonths);

    public static SecFilerKind KindOf(string ticker, string? sic, string? entityType, bool filesFundForms, bool hasRecentAnnual)
    {
        if (NonCommonSuffix().IsMatch(ticker))
        {
            return SecFilerKind.NonCommonListing;
        }

        if (filesFundForms || sic is "6221" or "6726" || string.Equals(entityType, "investment", StringComparison.OrdinalIgnoreCase))
        {
            return SecFilerKind.FundOrTrust;
        }

        if (sic == "6770")
        {
            return SecFilerKind.BlankCheck;
        }

        return hasRecentAnnual ? SecFilerKind.OperatingCompany : SecFilerKind.NoRecentAnnualReport;
    }

    /// <summary>A ticker suffix that marks a preferred share, warrant, unit or right: <c>-P*</c>, <c>-W*</c>, <c>-U</c>, <c>-UN</c>, <c>-R</c>, <c>-RT</c> (written with a dash, a dot or a slash).</summary>
    [GeneratedRegex(@"[-./](P[A-Z]?|WT[A-Z]?|W[A-Z]?|U|UN|R|RT|WS)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NonCommonSuffix();
}
