namespace Mottainai.Web.Application.Market;

/// <summary>
/// The historical simulator. The initial amount is invested on the first trading day of the start month and <c>monthly</c> on the first trading day of every month from the start month
/// through the month of the last value: <c>years × 12</c> contributions, so 5 years back from December 2026 starts in January 2022 and contributes 1.000 + 60 × 200. The lump sum
/// invests the same total on the first day. Fractions of a unit are allowed. It is real history, not a projection.
/// </summary>
public static class InvestmentSimulator
{
    public static SimulationResult? Simulate(IReadOnlyList<PricePoint> series, decimal initial, decimal monthly, int years)
    {
        if (series.Count == 0 || years < 1 || initial < 0 || monthly < 0 || initial + monthly == 0)
        {
            return null;
        }

        var asOf = series[^1];
        var wanted = new DateOnly(asOf.Date.Year, asOf.Date.Month, 1).AddMonths(-(years * 12 - 1));
        var firstOfMonths = series.GroupBy(p => (p.Date.Year, p.Date.Month)).OrderBy(g => g.Key)
            .Select(g => g.First()).Where(p => new DateOnly(p.Date.Year, p.Date.Month, 1) >= wanted).ToList();
        if (firstOfMonths.Count == 0 || firstOfMonths[0].Value <= 0)
        {
            return null;
        }

        var truncated = new DateOnly(firstOfMonths[0].Date.Year, firstOfMonths[0].Date.Month, 1) > wanted;
        var months = firstOfMonths.Count;
        var contributedTotal = initial + monthly * months;
        var lumpUnits = contributedTotal / firstOfMonths[0].Value;
        var units = initial / firstOfMonths[0].Value;
        var points = new List<SimulationPoint>(months + 1);
        var contributed = initial;
        foreach (var point in firstOfMonths)
        {
            units += monthly / point.Value;
            contributed += monthly;
            points.Add(new SimulationPoint(point.Date, Money(contributed), Money(units * point.Value), Money(lumpUnits * point.Value)));
        }

        // The last value closes both lines, so the chart ends today.
        points.Add(new SimulationPoint(asOf.Date, Money(contributedTotal), Money(units * asOf.Value), Money(lumpUnits * asOf.Value)));

        return new SimulationResult(
            new DateOnly(firstOfMonths[0].Date.Year, firstOfMonths[0].Date.Month, 1),
            months,
            Money(contributedTotal),
            Money(units * asOf.Value),
            Money(lumpUnits * asOf.Value),
            truncated,
            points);
    }

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
