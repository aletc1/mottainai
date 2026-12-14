namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// What the first half of the screen leaves: the companies that stopped at stage 0, 1 or 2 are final, the others wait for the percentiles. <c>ValuationInstrumentIds</c> are the stocks whose
/// price history the valuation range may read (the ones that got past the exclusions), so the caller can load exactly those and no more.
/// </summary>
public sealed class FunnelScreen
{
    internal FunnelScreen(IReadOnlyList<CompanyWork> works, IReadOnlyList<FunnelEvaluation> stopped, DateTimeOffset asOf)
    {
        Works = works;
        Stopped = stopped;
        AsOf = asOf;
        ValuationInstrumentIds = [.. works.Select(w => w.Company.InstrumentId)];
        YearEnds = works.ToDictionary(w => w.Company.InstrumentId, w => (IReadOnlyList<YearEnd>)[.. w.Years.Select(y => new YearEnd(y.FiscalYear, y.PeriodEnd))]);
    }

    internal IReadOnlyList<CompanyWork> Works { get; }

    internal IReadOnlyList<FunnelEvaluation> Stopped { get; }

    internal DateTimeOffset AsOf { get; }

    public IReadOnlyList<Guid> ValuationInstrumentIds { get; }

    /// <summary>The fiscal years of each of those stocks, so the caller can look up the closes at their ends.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<YearEnd>> YearEnds { get; }
}
