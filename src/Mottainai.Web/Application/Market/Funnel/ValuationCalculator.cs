namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The valuation range from fixed rules: earnings per share five years on at three growth rates, times the price-to-earnings the company is assumed to trade at, discounted back at the discount rate.
/// It is a range, not a target price. The exit price-to-earnings is the company's own year-end history when there are at least three points of it and the sector's current one otherwise, each capped by the
/// sector's median times the cap. The implied return uses the <b>undiscounted</b> base value (discounting it too would count the discount rate twice); the discounted values are only for placing the price in the range.
/// </summary>
public static class ValuationCalculator
{
    private const int MinOwnPeriods = 3;

    /// <summary>The range of every input and its current price-to-earnings (null where the earnings or the price are missing). The sector's current ratios of all the inputs give the fallback exit multiple.</summary>
    public static Dictionary<Guid, (ValuationRange Range, decimal? Pe)> Compute(IReadOnlyList<ValuationInput> inputs, FunnelParameters p, FxTable fx)
    {
        var current = new Dictionary<Guid, decimal>();
        foreach (var input in inputs)
        {
            if (FunnelAccountsEps(input) is { } eps and > 0 && input.PriceAccounts is > 0 and var price)
            {
                current[input.InstrumentId] = Math.Round(price / eps, 4, MidpointRounding.AwayFromZero);
            }
        }

        var bySector = inputs.Where(i => current.ContainsKey(i.InstrumentId)).GroupBy(i => i.Sector, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(i => current[i.InstrumentId]).Order().ToList(), StringComparer.Ordinal);
        var all = current.Values.Order().ToList();

        var result = new Dictionary<Guid, (ValuationRange, decimal?)>();
        foreach (var input in inputs)
        {
            var pool = bySector.TryGetValue(input.Sector, out var sector) && sector.Count >= p.MinPeers ? sector : all;
            result[input.InstrumentId] = (Range(input, pool, p, fx), current.TryGetValue(input.InstrumentId, out var pe) ? pe : null);
        }

        return result;
    }

    private static decimal? FunnelAccountsEps(ValuationInput input) => FunnelAccounts.Eps(input.Years[^1]).Value;

    private static ValuationRange Range(ValuationInput input, IReadOnlyList<decimal> sectorPe, FunnelParameters p, FxTable fx)
    {
        var currency = input.Currency;
        var latest = input.Years[^1];
        var (eps, basis) = FunnelAccounts.Eps(latest);
        var series = input.Years.Select(y => (y.FiscalYear, Eps: FunnelAccounts.Eps(y).Value)).Where(x => x.Eps is not null).Select(x => (x.FiscalYear, Eps: x.Eps!.Value)).ToList();
        if (eps is null)
        {
            return ValuationRange.None("no-eps", currency);
        }

        if (eps <= 0)
        {
            return ValuationRange.None("negative-eps", currency) with { Eps = eps, EpsBasis = basis, EpsYears = series.Count };
        }

        if (series.Count < p.MinEpsYears)
        {
            return ValuationRange.None("few-eps-years", currency) with { Eps = eps, EpsBasis = basis, EpsYears = series.Count };
        }

        if (input.PriceAccounts is not > 0 and var _)
        {
            return ValuationRange.None("no-price", currency) with { Eps = eps, EpsBasis = basis, EpsYears = series.Count };
        }

        // Growth: from the earliest year of positive earnings at least two years back to the latest, kept inside the floor and the cap.
        var start = series.Where(x => x.Eps > 0 && latest.FiscalYear - x.FiscalYear >= 2).OrderBy(x => x.FiscalYear).Cast<(int FiscalYear, decimal Eps)?>().FirstOrDefault();
        if (start is not { } from || DecimalMath.Root(eps.Value / from.Eps, latest.FiscalYear - from.FiscalYear) is not { } root)
        {
            return ValuationRange.None("growth-unmeasurable", currency) with { Eps = eps, EpsBasis = basis, EpsYears = series.Count };
        }

        var baseGrowth = Math.Round(Math.Clamp(root - 1m, p.GrowthFloor, p.GrowthCap), 6, MidpointRounding.AwayFromZero);
        var low = Math.Max(baseGrowth - p.ScenarioSpread, p.PessimisticFloor);
        var high = baseGrowth + p.ScenarioSpread;

        var (exit, source) = ExitMultiples(input, series, sectorPe, p, fx);
        if (exit is not { } pe)
        {
            return ValuationRange.None("no-exit-pe", currency) with { Eps = eps, EpsBasis = basis, EpsYears = series.Count };
        }

        var pessimistic = Scenario(eps.Value, low, pe.Low, p);
        var central = Scenario(eps.Value, baseGrowth, pe.Median, p);
        var optimistic = Scenario(eps.Value, high, pe.High, p);
        if (pessimistic is null || central is null || optimistic is null)
        {
            return ValuationRange.None("growth-unmeasurable", currency) with { Eps = eps, EpsBasis = basis, EpsYears = series.Count };
        }

        var price = input.PriceAccounts!.Value;
        decimal? dividendYield = latest.DividendsPaid is { } dividends && input.CapAccounts is > 0 and var cap ? Math.Round(Math.Abs(dividends) / cap, 6, MidpointRounding.AwayFromZero) : null;
        var (priceReturn, implied) = ImpliedReturn(central, price, p.ValuationYears, dividendYield);
        var position = Position(price, pessimistic, optimistic);

        return new ValuationRange(null, currency, eps, basis, series.Count, source, pessimistic, central, optimistic, Math.Round(price, 4, MidpointRounding.AwayFromZero), priceReturn, implied, dividendYield, position);
    }

    /// <summary>The company's own price-to-earnings at each fiscal year-end that has positive earnings and a stored close (converted to the accounts' currency at that day's ECB rate), oldest year first, ascending by year.</summary>
    public static IReadOnlyList<(int FiscalYear, decimal Pe)> OwnPeHistory(ValuationInput input, IReadOnlyList<(int FiscalYear, decimal Eps)> series, FxTable fx)
    {
        var own = new List<(int, decimal)>();
        foreach (var (year, eps) in series.Where(x => x.Eps > 0).OrderBy(x => x.FiscalYear))
        {
            if (input.Closes.FirstOrDefault(c => c.FiscalYear == year) is { } close && fx.Convert(close.Close, close.Currency, input.Currency, close.Date) is { } price && price > 0)
            {
                own.Add((year, Math.Round(price / eps, 4, MidpointRounding.AwayFromZero)));
            }
        }

        return own;
    }

    /// <summary>The yearly return that takes a price to the base scenario's undiscounted value, plus the dividend yield when known. Null when the root cannot be taken.</summary>
    public static (decimal? PriceReturn, decimal? Implied) ImpliedReturn(ValuationScenario baseScenario, decimal price, int years, decimal? dividendYield)
    {
        decimal? priceReturn = price > 0 && DecimalMath.Root(baseScenario.EpsAtEnd * baseScenario.ExitPe / price, years) is { } r ? Math.Round(r - 1m, 6, MidpointRounding.AwayFromZero) : null;

        return (priceReturn, priceReturn is { } pr ? pr + (dividendYield ?? 0m) : null);
    }

    /// <summary>Where a price sits against the three scenarios' discounted values: <c>belowPessimistic</c>, <c>withinRange</c> or <c>aboveOptimistic</c>.</summary>
    public static string Position(decimal price, ValuationScenario pessimistic, ValuationScenario optimistic) =>
        price < pessimistic.Value ? "belowPessimistic" : price > optimistic.Value ? "aboveOptimistic" : "withinRange";

    private sealed record Exit(decimal Low, decimal Median, decimal High);

    private static (Exit? Exit, string? Source) ExitMultiples(ValuationInput input, IReadOnlyList<(int FiscalYear, decimal Eps)> series, IReadOnlyList<decimal> sectorPe, FunnelParameters p, FxTable fx)
    {
        var own = OwnPeHistory(input, series, fx);

        if (own.Count >= MinOwnPeriods)
        {
            var ownPe = own.Select(o => o.Pe).Order().ToList();
            var cap = sectorPe.Count > 0 ? DecimalMath.Quantile(sectorPe, 0.5m) * p.ExitPeSectorCap : decimal.MaxValue;

            return (new Exit(Math.Min(DecimalMath.Quantile(ownPe, 0.25m), cap), Math.Min(DecimalMath.Quantile(ownPe, 0.5m), cap), Math.Min(DecimalMath.Quantile(ownPe, 0.75m), cap)), "own");
        }

        return sectorPe.Count == 0 ? (null, null) : (new Exit(DecimalMath.Quantile(sectorPe, 0.25m), DecimalMath.Quantile(sectorPe, 0.5m), DecimalMath.Quantile(sectorPe, 0.75m)), "sector");
    }

    private static ValuationScenario? Scenario(decimal eps, decimal growth, decimal exitPe, FunnelParameters p)
    {
        if (DecimalMath.TryIntPow(1m + growth, p.ValuationYears) is not { } grown || DecimalMath.TryIntPow(1m + p.DiscountRate, p.ValuationYears) is not { } discount || discount <= 0)
        {
            return null;
        }

        var epsAtEnd = eps * grown;

        return new ValuationScenario(Math.Round(growth, 6, MidpointRounding.AwayFromZero), Math.Round(exitPe, 4, MidpointRounding.AwayFromZero), Math.Round(epsAtEnd, 6, MidpointRounding.AwayFromZero), Math.Round(epsAtEnd * exitPe / discount, 4, MidpointRounding.AwayFromZero));
    }
}
