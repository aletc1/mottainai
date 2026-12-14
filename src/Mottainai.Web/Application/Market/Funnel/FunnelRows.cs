using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>Between the screen's result and the rows that keep it (and back to what the lists need).</summary>
public static class FunnelRows
{
    public static MarketFunnelEvaluation ToRow(Guid runId, FunnelEvaluation e) => new()
    {
        RunId = runId,
        InstrumentId = e.InstrumentId,
        Region = e.Region,
        Country = e.Country,
        SectorKey = e.SectorKey,
        IndustryKey = e.IndustryKey,
        ClassificationOrigin = e.ClassificationOrigin,
        Stage = e.Stage,
        Reason = e.Reason?.ToString(),
        FailedRule = e.FailedRule,
        FailedValue = e.FailedValue,
        Quality = e.Quality,
        FcfYield = e.FcfYield,
        EvEbitda = e.EvEbitda,
        NetDebtEbitda = e.NetDebtEbitda,
        ShareGrowth = e.ShareGrowth,
        Pe = e.Pe,
        FcfCv = e.FcfCv,
        QualityPct = e.QualityPct,
        FcfYieldPct = e.FcfYieldPct,
        EvEbitdaPct = e.EvEbitdaPct,
        PricePct = e.PricePct,
        Score = e.Score,
        PeerLevel = e.PeerLevel,
        GlobalRank = e.GlobalRank,
        Valuation = e.Valuation is null ? null : FunnelJson.Write(e.Valuation),
    };

    public static MarketFunnelMetrics? ToMetricsRow(Guid runId, FunnelEvaluation e) =>
        e.Metrics is null ? null : new MarketFunnelMetrics { RunId = runId, InstrumentId = e.InstrumentId, Metrics = FunnelJson.Write(e.Metrics) };

    public static MarketFocusChange ToRow(Guid runId, string scope, FocusMovement m) => new()
    {
        RunId = runId,
        Scope = scope,
        InstrumentId = m.InstrumentId,
        Change = m.Change.ToString(),
        PreviousRank = m.PreviousRank,
        NewRank = m.NewRank,
        NewStage = m.NewStage,
        Reason = m.Reason.ToString(),
        ReasonDetail = m.Detail,
    };

    public static FocusCompany ToFocusCompany(MarketFunnelEvaluation r, string key) =>
        new(r.InstrumentId, key, r.Region, r.SectorKey, r.IndustryKey, r.GlobalRank, r.Stage, Enum.TryParse<FunnelReason>(r.Reason, out var reason) ? reason : null, r.FailedRule);

    public static FocusCompany ToFocusCompany(FunnelEvaluation e) => new(e.InstrumentId, e.Key, e.Region, e.SectorKey, e.IndustryKey, e.GlobalRank, e.Stage, e.Reason, e.FailedRule);
}
