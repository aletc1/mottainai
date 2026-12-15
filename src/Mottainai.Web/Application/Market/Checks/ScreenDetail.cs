using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>Turns the criteria of the initial screen into the JSON stored in <c>instrument_screens.detail</c> and back. No text is stored, only what the sentence is built from.</summary>
public static class ScreenDetail
{
    private sealed record Body(string Key, string Outcome, string? Reason, IReadOnlyDictionary<string, decimal>? Figures, IReadOnlyDictionary<string, string>? Labels);

    public static string Write(InitialScreenResult screen) => FunnelJson.Write(screen.Lines.Select(l => new Body(l.Key, l.Outcome.ToString(), l.Reason, l.Figures, l.Labels)).ToList());

    public static IReadOnlyList<ScreenLine> Read(string? detail) =>
        [.. (FunnelJson.Read<List<Body>>(detail) ?? []).Select(b => new ScreenLine(
            b.Key,
            Enum.TryParse<ScreenOutcome>(b.Outcome, out var outcome) ? outcome : ScreenOutcome.NoData,
            b.Reason,
            new SortedDictionary<string, decimal>(b.Figures?.ToDictionary(f => f.Key, f => f.Value) ?? [], StringComparer.Ordinal),
            new SortedDictionary<string, string>(b.Labels?.ToDictionary(l => l.Key, l => l.Value) ?? [], StringComparer.Ordinal)))];

    /// <summary>
    /// Whether the stored criteria equal the next ones, compared as values: PostgreSQL's jsonb does not keep the order of keys or the spacing, so the text read back is never the text written, and a comparison of texts would rewrite every row every night.
    /// </summary>
    public static bool Same(string? stored, InitialScreenResult next)
    {
        var have = Read(stored);

        return have.Count == next.Lines.Count && have.Zip(next.Lines).All(pair =>
            pair.First.Key == pair.Second.Key
            && pair.First.Outcome == pair.Second.Outcome
            && pair.First.Reason == pair.Second.Reason
            && pair.First.Figures.Count == pair.Second.Figures.Count && pair.First.Figures.All(f => pair.Second.Figures.TryGetValue(f.Key, out var v) && v == f.Value)
            && pair.First.Labels.Count == pair.Second.Labels.Count && pair.First.Labels.All(l => pair.Second.Labels.TryGetValue(l.Key, out var v) && v == l.Value));
    }
}
