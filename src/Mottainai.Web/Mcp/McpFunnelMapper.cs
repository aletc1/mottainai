using System.Globalization;
using Mottainai.Web.Application.Commands.Market.Funnel;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp;

/// <summary>
/// Shapes the weekly screen's answers for a model (INV-6): compact and columnar, every answer with the run it is from and the version of its parameters, and the line that says it is a deterministic screen with fixed rules.
/// It renames, rounds and nests; the figures are the ones the API and the page show. Names, sectors and keys are catalogue data, never bank data.
/// </summary>
public static class McpFunnelMapper
{
    private static readonly string[] StageNames = ["universe", "exclusions", "filters", "quality", "price", "scored"];

    public static object Run(FunnelRunInfoDto run) => new { date = run.AsOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), paramsVersion = run.ParamsVersion, run = run.Id };

    private static string? Sector(string? key) => Taxonomy.Current.Sector(key)?.En;

    private static string? Industry(string? key) => Taxonomy.Current.Industry(key)?.En;

    private static object? Standing(FocusStandingDto? s) => s is null ? null : new { s.InFocus, since = s.Since?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), s.ConsecutiveRuns, s.TimesEntered };

    public static object Status(InstrumentFunnelDto f, McpUrls urls) => new
    {
        run = Run(f.Run),
        key = f.Key,
        name = f.Name,
        region = f.Region,
        country = f.Country,
        sector = Sector(f.SectorKey),
        industry = Industry(f.IndustryKey),
        classificationOrigin = f.ClassificationOrigin,
        stage = f.Stage,
        stageName = f.Stage is >= 0 and <= 5 ? StageNames[f.Stage] : null,
        scored = f.GlobalRank is not null,
        globalRank = f.GlobalRank,
        stoppedBy = f.Reason is null ? null : new { reason = f.Reason, rule = f.FailedRule, value = f.FailedValue },
        figures = new
        {
            quality = f.Ratios.Quality,
            fcfYield = f.Ratios.FcfYield,
            evToEbitda = f.Ratios.EvEbitda,
            netDebtToEbitda = f.Ratios.NetDebtEbitda,
            shareGrowthPerYear = f.Ratios.ShareGrowth,
            priceToEarnings = f.Ratios.Pe,
            fcfVariation = f.Ratios.FcfCv,
        },
        percentiles = new { quality = f.Ratios.QualityPct, fcfYield = f.Ratios.FcfYieldPct, evToEbitda = f.Ratios.EvEbitdaPct, price = f.Ratios.PricePct, score = f.Ratios.Score, peerLevel = f.Ratios.PeerLevel },
        inFocus = new { global = Standing(f.Global), region = Standing(f.InRegion) },
        inputs = f.Metrics is null ? null : new
        {
            accountsCurrency = f.Metrics.AccountsCurrency,
            columns = new[] { "figure", "value", "fiscalYear", "source", "basis" },
            rows = f.Metrics.Figures.Select(x => new object?[] { x.Key, x.Value.Value, x.Value.FiscalYear, x.Value.Source, x.Value.Basis }),
            freeCashFlowRule = f.Metrics.FcfRule,
            freeCashFlowByYear = f.Metrics.FcfByYear.Select(y => new object?[] { y.FiscalYear, y.Value }),
            marketCap = f.Metrics.MarketCap,
            price = f.Metrics.Price,
            quoteCurrency = f.Metrics.PriceCurrency,
            priceAt = f.Metrics.PriceAt,
        },
        history = new
        {
            columns = new[] { "runDate", "stage", "reason", "rule", "globalRank" },
            rows = f.History.Select(h => new object?[] { h.AsOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), h.Stage, h.Reason, h.FailedRule, h.GlobalRank }),
        },
        appLink = McpMarketMapper.AppLink(urls, f.Key),
        note = McpNotes.Funnel,
    };

    public static object Valuation(InstrumentFunnelDto f, McpUrls urls)
    {
        var v = f.Valuation;

        return new
        {
            run = Run(f.Run),
            key = f.Key,
            name = f.Name,
            available = v is { Available: true },
            reason = v?.Reason ?? (f.Stage < 2 ? "stopped-before-valuation" : null),
            currency = v?.Currency,
            eps = v?.Eps,
            epsBasis = v?.EpsBasis,
            epsYears = v?.EpsYears,
            exitPeSource = v?.PeSource,
            scenarios = v is { Available: true }
                ? new
                {
                    columns = new[] { "scenario", "growthPerYear", "exitPriceToEarnings", "epsInFiveYears", "valueToday" },
                    rows = new[]
                    {
                        new object?[] { "pessimistic", v.Pessimistic!.Growth, v.Pessimistic.ExitPe, v.Pessimistic.EpsAtEnd, v.Pessimistic.Value },
                        new object?[] { "base", v.Base!.Growth, v.Base.ExitPe, v.Base.EpsAtEnd, v.Base.Value },
                        new object?[] { "optimistic", v.Optimistic!.Growth, v.Optimistic.ExitPe, v.Optimistic.EpsAtEnd, v.Optimistic.Value },
                    },
                }
                : null,
            price = v?.Price,
            position = v?.Position,
            priceReturnPerYear = v?.PriceReturn,
            dividendYield = v?.DividendYield,
            impliedReturnPerYear = v?.ImpliedReturn,
            method = "Value today = earnings per share in five years (current earnings grown at the scenario's rate) times the exit price-to-earnings, discounted at 9 % a year. The implied return is the yearly rate that takes today's price to the base scenario's undiscounted value, plus the dividend yield when known.",
            appLink = McpMarketMapper.AppLink(urls, f.Key),
            note = McpNotes.Funnel,
        };
    }

    /// <summary>The standing that goes with the list: the region's in a plain regional list, the global one everywhere else.</summary>
    private static FocusStandingDto Standing(FocusItemDto i, string scope) =>
        i.InRegion is { InFocus: true } && scope.StartsWith("region:", StringComparison.Ordinal) && !scope.Contains(',', StringComparison.Ordinal) ? i.InRegion : i.Global;

    /// <summary>The page of a list in the app, so Claude can point the person to it: the scope and the run (a week) are in the address, as the page reads them.</summary>
    public static string FocusLink(McpUrls urls, string scope, Guid run) => $"{urls.Origin}/market/focus?scope={Uri.EscapeDataString(scope)}&run={run}";

    public static object FocusList(FocusListDto l, McpUrls urls) => new
    {
        run = Run(l.Run),
        scope = l.Scope,
        size = l.Size,
        maxPerSectorInGlobalList = l.MaxPerSector,
        ranked = l.Ranked,
        columns = new[] { "rank", "globalRank", "key", "name", "region", "sector", "score", "valuationPosition", "impliedReturnPerYear", "movement", "previousRank", "inFocusSince", "runsInFocus", "timesEntered" },
        items = l.Items.Select(i => new object?[]
        {
            i.Rank, i.GlobalRank, i.Key, i.Name, i.Region, Sector(i.SectorKey), i.Score, i.ValuationPosition, i.ImpliedReturn, i.Movement?.Change, i.Movement?.PreviousRank,
            Standing(i, l.Scope).Since?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Standing(i, l.Scope).ConsecutiveRuns,
            Standing(i, l.Scope).TimesEntered,
        }),
        appLink = FocusLink(urls, l.Scope, l.Run.Id),
        note = McpNotes.Funnel,
    };

    public static object FocusChanges(FocusChangesDto c, McpUrls urls) => new
    {
        run = Run(c.Run),
        previousRun = c.Previous is null ? null : Run(c.Previous),
        scope = c.Scope,
        columns = new[] { "change", "key", "name", "previousRank", "newRank", "stoppedAtStage", "reason", "detail" },
        movements = c.Movements.Select(m => new object?[] { m.Change, m.Key, m.Name, m.PreviousRank, m.NewRank, m.NewStage, m.Reason, m.Detail }),
        reasons = "Score: its score changed (or others' did; detail sector-cap when the cap per sector pushed it out). Filter: it fails the rule in detail. Data: a figure the rule needs is missing. Params: the screen's parameters changed since the last run, and the detail has the original reason.",
        appLink = FocusLink(urls, c.Scope, c.Run.Id),
        note = McpNotes.Funnel,
    };

    public static object SectorComparison(SectorComparisonDto c) => new
    {
        run = Run(c.Run),
        key = c.Key,
        sector = Sector(c.SectorKey),
        companies = c.Companies,
        comparedAgainst = c.Level,
        columns = new[] { "figure", "value", "sectorMedian", "sectorLowerQuartile", "sectorUpperQuartile", "companiesWithFigure" },
        figures = c.Figures.Select(f => new object?[] { f.Name, f.Value, f.Median, f.Lower, f.Upper, f.Count }),
        note = McpNotes.Funnel,
    };
}
