namespace Mottainai.Web.Application.Market.Checks;

/// <summary>One criterion of the initial screen: its outcome, why when there is no data, and the figures (the threshold included) and labels the sentence is built from. Never a text.</summary>
public sealed record ScreenLine(
    string Key,
    ScreenOutcome Outcome,
    string? Reason,
    IReadOnlyDictionary<string, decimal> Figures,
    IReadOnlyDictionary<string, string> Labels)
{
    public static ScreenLine Of(string key, ScreenOutcome outcome, string? reason = null, IEnumerable<(string Name, decimal Value)>? figures = null, IEnumerable<(string Name, string Value)>? labels = null) =>
        new(key, outcome, reason, new SortedDictionary<string, decimal>((figures ?? []).ToDictionary(f => f.Name, f => f.Value), StringComparer.Ordinal), new SortedDictionary<string, string>((labels ?? []).ToDictionary(l => l.Name, l => l.Value), StringComparer.Ordinal));
}
