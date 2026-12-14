using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>Builds the annual accounts shown on the asset page and given to Claude from the stored current rows. Pure: the same rows always give the same view.</summary>
public static class AnnualAccountsView
{
    public const int YearsShown = 5;

    /// <summary>The source that wins when two have the same fiscal year: the official ones (INV-5) over Yahoo.</summary>
    private static readonly string[] SourcePreference = ["sec", "esef", "yahoo-fundamentals"];

    /// <summary>Sources whose terms allow personal use only; the page says so.</summary>
    public static bool IsPersonalUse(string source) => source == "yahoo-fundamentals";

    /// <summary>The accounts of an instrument as the page shows them: the stored current rows, converted when the display currency asks and every year has an ECB rate.</summary>
    public static async Task<AnnualAccountsDto?> LoadAsync(IAppDbContext db, Guid instrumentId, string? display, CancellationToken cancellationToken)
    {
        var years = await db.FundamentalYears.AsNoTracking().Where(y => y.InstrumentId == instrumentId && y.SupersededAt == null).ToListAsync(cancellationToken);
        if (years.Count == 0)
        {
            return null;
        }

        var currencies = years.Select(y => y.Currency).Append(display ?? string.Empty).Where(c => c.Length > 0).Distinct().ToList();
        var fx = new FxTable(await db.FxRates.AsNoTracking().Where(r => currencies.Contains(r.Currency)).ToListAsync(cancellationToken));

        return Build(years, display, fx);
    }

    public static AnnualAccountsDto? Build(IReadOnlyList<MarketFundamentalYear> current, string? display, FxTable fx)
    {
        var years = PreferredPerYear(current).OrderByDescending(y => y.FiscalYear).Take(YearsShown).OrderBy(y => y.FiscalYear).ToList();
        if (years.Count == 0)
        {
            return null;
        }

        var accounts = years[^1].Currency;
        // Mixed currencies across years (a company that changed its reporting currency) cannot be shown in one: each stays as stated and the page is not converted.
        var sameCurrency = years.All(y => string.Equals(y.Currency, accounts, StringComparison.OrdinalIgnoreCase));
        var target = display is not null && sameCurrency && !string.Equals(display, accounts, StringComparison.OrdinalIgnoreCase) && years.All(y => fx.Convert(1m, accounts, display, y.PeriodEnd) is not null) ? display : null;

        decimal? M(decimal? value, DateOnly date) => value is null ? null : target is null ? value : Math.Round(fx.Convert(value.Value, accounts, target, date)!.Value, 2, MidpointRounding.AwayFromZero);

        var source = years[^1].Source;

        return new AnnualAccountsDto(
            target ?? accounts,
            accounts,
            target is not null,
            [.. years.Select(y => new AnnualYearDto(y.FiscalYear, y.PeriodEnd, M(y.Revenue, y.PeriodEnd), M(y.OperatingIncome, y.PeriodEnd), M(y.NetIncome, y.PeriodEnd), M(y.FreeCashFlow, y.PeriodEnd), M(y.NetDebt, y.PeriodEnd), y.DilutedShares, y.DebtIncludesLeases))],
            source,
            years.Max(y => y.LastConfirmedAt),
            IsPersonalUse(source));
    }

    /// <summary>The current rows with one per fiscal year (the most trusted source's), oldest first: what the page, the tools and the funnel all read.</summary>
    public static List<MarketFundamentalYear> PreferredPerYear(IEnumerable<MarketFundamentalYear> current) =>
        [.. current.Where(y => y.SupersededAt is null).GroupBy(y => y.FiscalYear).Select(g => g.OrderBy(y => Rank(y.Source)).First()).OrderBy(y => y.FiscalYear)];

    private static int Rank(string source) => Array.IndexOf(SourcePreference, source) is var i and >= 0 ? i : SourcePreference.Length;
}
