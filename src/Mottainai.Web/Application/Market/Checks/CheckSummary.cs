namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The counts of a stock's checks, overall and per question. Only counts: no overall grade, colour or label.</summary>
public sealed record CheckSummary(CheckCounts Total, IReadOnlyDictionary<CheckQuestion, CheckCounts> PerQuestion)
{
    public static CheckSummary Of(IEnumerable<(string Key, CheckLevel Level)> checks)
    {
        var list = checks.ToList();

        return new CheckSummary(
            CheckCounts.Of(list.Select(c => c.Level)),
            Enum.GetValues<CheckQuestion>().ToDictionary(q => q, q => CheckCounts.Of(list.Where(c => CheckKeys.QuestionOf(c.Key) == q).Select(c => c.Level))));
    }

    public static CheckSummary Of(IEnumerable<CheckResult> results) => Of(results.Select(r => (r.Key, r.Level)));

    /// <summary>The rank a level sorts by when alerts go first.</summary>
    public static int Severity(CheckLevel level) => level switch
    {
        CheckLevel.Alert => 0,
        CheckLevel.Warn => 1,
        CheckLevel.NoData => 2,
        CheckLevel.Info => 3,
        CheckLevel.Ok => 4,
        _ => 5,
    };
}
