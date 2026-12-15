using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>One figure of one fiscal year where Yahoo and an official source both have a value in the same currency, and how far apart they are (a fraction of the official value).</summary>
public sealed record FigureDifference(string InstrumentKey, int FiscalYear, string Figure, decimal Relative);

/// <summary>How many pairs a figure has and how many of them agree within the tolerance.</summary>
public sealed record FigureAgreement(string Figure, int Pairs, int Within);

public sealed record ComparisonResult(IReadOnlyList<FigureAgreement> Figures, IReadOnlyList<FigureDifference> Worst);

/// <summary>
/// The check of INV-5 that decides whether Yahoo and the official accounts tell the same story (admin only): per figure, the share of pairs within a tolerance, and the largest differences. Net debt and
/// debt are left out on purpose: Yahoo counts lease liabilities, the official figure does not (a stated difference of definition, not an error). Capex and dividends paid are compared by size, because Yahoo
/// stores them negative and the SEC's payment concepts are positive.
/// </summary>
public static class YahooComparison
{
    public const decimal Tolerance = 0.02m;

    public const int WorstCount = 5;

    private static readonly HashSet<string> Skipped = new(StringComparer.Ordinal) { FundamentalFigures.NetDebt, FundamentalFigures.TotalDebt, FundamentalFigures.LeaseObligations };

    private static readonly HashSet<string> PaidOut = new(StringComparer.Ordinal) { FundamentalFigures.Capex, FundamentalFigures.DividendsPaid };

    public static ComparisonResult Compare(IEnumerable<(string Key, MarketFundamentalYear Yahoo, MarketFundamentalYear Official)> pairs)
    {
        var differences = new List<FigureDifference>();
        foreach (var (key, yahoo, official) in pairs)
        {
            if (yahoo.FiscalYear != official.FiscalYear || !string.Equals(yahoo.Currency, official.Currency, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var figure in FundamentalFigures.All.Where(f => !Skipped.Contains(f)))
            {
                if (yahoo.Figure(figure) is not { } y || official.Figure(figure) is not { } o)
                {
                    continue;
                }

                // Yahoo stores money paid out as a negative and the SEC's payment concepts are positive: the same payment, so only its size is compared.
                (y, o) = PaidOut.Contains(figure) ? (Math.Abs(y), Math.Abs(o)) : (y, o);
                differences.Add(new FigureDifference(key, official.FiscalYear, figure, Relative(y, o)));
            }
        }

        var figures = differences.GroupBy(d => d.Figure).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new FigureAgreement(g.Key, g.Count(), g.Count(d => d.Relative <= Tolerance))).ToList();
        var worst = differences.OrderByDescending(d => d.Relative).ThenBy(d => d.InstrumentKey, StringComparer.Ordinal).ThenBy(d => d.FiscalYear).ThenBy(d => d.Figure, StringComparer.Ordinal).Take(WorstCount).ToList();

        return new ComparisonResult(figures, worst);
    }

    /// <summary>|yahoo − official| over |official|; two zeros agree, and a zero official value against anything else is a full (100 %) difference.</summary>
    public static decimal Relative(decimal yahoo, decimal official)
    {
        if (official == 0m)
        {
            return yahoo == 0m ? 0m : 1m;
        }

        return Math.Abs(yahoo - official) / Math.Abs(official);
    }
}
