using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market.Checks;

/// <summary>Plain DTOs from the engine's results, shared by the API and the MCP tool.</summary>
public static class CheckMapper
{
    public static string QuestionName(CheckQuestion question) => question switch
    {
        CheckQuestion.Expensive => "expensive",
        CheckQuestion.Business => "business",
        CheckQuestion.Growth => "growth",
        CheckQuestion.Debt => "debt",
        CheckQuestion.Risk => "risk",
        _ => "data",
    };

    public static CheckLineDto Line(CheckResult r) => new(r.Key, QuestionName(r.Question), r.Level.ToString(), r.Reason, r.Figures, r.Labels, r.Notes);

    public static OrderLineDto Line(OrderLine l) => new(l.Key, l.Level.ToString(), l.Figures, l.Labels);

    public static CheckCountsDto Counts(CheckCounts c) => new(c.Alerts, c.Warnings, c.Ok, c.Info, c.NoData);

    public static ScreenCountsDto ScreenCounts(MarketInstrumentScreen s) => new(s.Met, s.NotMet, s.NoData, s.NotApplicable);

    public static ScreenDto Screen(MarketInstrumentScreen s) => new(
        ScreenCounts(s),
        [.. ScreenDetail.Read(s.Detail).OrderBy(l => ScreenKeys.All.ToList().IndexOf(l.Key)).Select(l => new ScreenLineDto(l.Key, l.Outcome.ToString(), l.Reason, l.Figures, l.Labels))],
        s.ComputedAt);

    public static CheckSummaryDto Summary(CheckSummary s) => new(Counts(s.Total), s.PerQuestion.ToDictionary(q => QuestionName(q.Key), q => Counts(q.Value), StringComparer.Ordinal));
}
