using System.Globalization;
using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp;

/// <summary>
/// Shapes the warning checks for a model (INV-7): every line with its level, figures (the thresholds that applied are among them), labels (dates, sources, bases), notes and the English "why it matters", the counts, the live "Before you place an order", and
/// the version of the thresholds with the weekly run and the risk-free reference they used. The figures are the ones the page shows; nothing here is bank data.
/// </summary>
public static class McpCheckMapper
{
    public static object Checks(InstrumentChecksDto c, McpUrls urls) => new
    {
        key = c.Key,
        name = c.Name,
        market = c.Market,
        computed = c.ComputedAt?.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture),
        paramsVersion = c.ParamsVersion,
        weeklyRun = c.FunnelRun is null ? null : new { run = c.FunnelRun, date = c.FunnelAsOf?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
        riskFreeReference = c.Reference is null ? null : new { rate = c.Reference.Rate, label = c.Reference.Label, date = c.Reference.AsOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
        summary = new
        {
            total = c.Summary.Total,
            perQuestion = c.Summary.PerQuestion,
        },
        checks = c.Checks.Select(Line),
        initialScreen = c.Screen is null ? null : new
        {
            met = c.Screen.Counts.Met,
            notMet = c.Screen.Counts.NotMet,
            noData = c.Screen.Counts.NoData,
            notApplicable = c.Screen.Counts.NotApplicable,
            computed = c.Screen.ComputedAt.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture),
            criteria = c.Screen.Lines.Select(l => new { criterion = l.Key, name = CheckTexts.ScreenCriteria.GetValueOrDefault(l.Key), outcome = l.Outcome, reason = l.Reason, figures = l.Figures, labels = l.Labels }),
            note = CheckTexts.ScreenNote,
        },
        beforeYouPlaceAnOrder = c.BeforeOrder.Select(l => new { check = l.Key, level = l.Level, figures = l.Figures, labels = l.Labels }),
        appLink = McpMarketMapper.AppLink(urls, c.Key),
        note = McpNotes.Checks,
    };

    private static object Line(CheckLineDto l)
    {
        var question = Enum.GetValues<CheckQuestion>().First(q => CheckMapper.QuestionName(q) == l.Question);

        return new
        {
            question = CheckTexts.Questions[question],
            check = l.Key,
            level = l.Level,
            reason = l.Reason,
            figures = l.Figures,
            labels = l.Labels,
            notes = l.Notes,
            whyItMatters = CheckTexts.WhyItMatters.GetValueOrDefault(l.Key),
        };
    }
}
