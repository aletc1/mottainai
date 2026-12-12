namespace Mottainai.Web.Application.Banking;

/// <summary>
/// The explicit windows to try when <c>strategy=longest</c> is unreliable or comes back empty (the sandbox answered an empty page while the account held years of
/// transactions), deepest first. A bank refuses a window it cannot serve (<c>TransactionsPeriodRejected</c>), so the caller moves to the next rung.
/// </summary>
public static class HistoryLadder
{
    public const string LongestLabel = "longest";
    public const string IncrementalLabel = "incremental";

    public static IReadOnlyList<HistoryWindow> Windows(DateOnly today) =>
    [
        new("10y", today.AddYears(-10)),
        new("5y", today.AddYears(-5)),
        new("2y", today.AddYears(-2)),
        new("1y", today.AddYears(-1)),
        new("90d", today.AddDays(-90)),
    ];
}
