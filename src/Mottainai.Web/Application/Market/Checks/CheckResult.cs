namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// One check's outcome for one stock: the level, why when there is none (<c>Reason</c>, a technical code), and the facts the sentence is built from. <c>Figures</c> are numbers (fractions are fractions: 0.147 is 14.7 %; the thresholds that applied are in here too)
/// and <c>Labels</c> are dates, sources, currencies and bases. Both are sorted by name so the same input always gives the same bytes. No text is stored: the page and the MCP answer write the sentence.
/// </summary>
public sealed record CheckResult(
    string Key,
    CheckLevel Level,
    string? Reason,
    IReadOnlyDictionary<string, decimal> Figures,
    IReadOnlyDictionary<string, string> Labels,
    IReadOnlyList<string> Notes)
{
    public CheckQuestion Question => CheckKeys.QuestionOf(Key);

    public static CheckResult Of(string key, CheckLevel level, string? reason = null, IEnumerable<(string Name, decimal Value)>? figures = null, IEnumerable<(string Name, string Value)>? labels = null, IEnumerable<string>? notes = null) =>
        new(key, level, reason, Sorted(figures ?? []), Sorted(labels ?? []), [.. (notes ?? []).Order(StringComparer.Ordinal)]);

    public static CheckResult NoData(string key, string reason, IEnumerable<(string Name, string Value)>? labels = null) => Of(key, CheckLevel.NoData, reason, labels: labels);

    public static CheckResult NotApplicable(string key, string reason) => Of(key, CheckLevel.NotApplicable, reason);

    private static SortedDictionary<string, T> Sorted<T>(IEnumerable<(string Name, T Value)> items) => new(items.ToDictionary(i => i.Name, i => i.Value), StringComparer.Ordinal);
}
