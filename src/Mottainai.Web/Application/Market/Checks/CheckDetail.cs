using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>Turns a check's figures, labels and notes into the JSON stored in <c>instrument_checks.detail</c> and back. No text is stored, only what the sentence is built from.</summary>
public static class CheckDetail
{
    private sealed record Body(IReadOnlyDictionary<string, decimal>? Figures, IReadOnlyDictionary<string, string>? Labels, IReadOnlyList<string>? Notes);

    // The figure that stands for a line in the history of its levels: the first of these a check has.
    private static readonly string[] MainFigures = ["value", "current", "ratio", "percentile", "growth", "payout", "months", "drawdown", "move", "positive", "falls", "volatility", "price", "days"];

    public static string Write(CheckResult result) => FunnelJson.Write(new Body(result.Figures, result.Labels, result.Notes));

    public static CheckResult Read(string key, string level, string? reason, string? detail)
    {
        var body = FunnelJson.Read<Body>(detail);

        return new CheckResult(
            key,
            Enum.Parse<CheckLevel>(level),
            reason,
            new SortedDictionary<string, decimal>(body?.Figures?.ToDictionary(f => f.Key, f => f.Value) ?? [], StringComparer.Ordinal),
            new SortedDictionary<string, string>(body?.Labels?.ToDictionary(f => f.Key, f => f.Value) ?? [], StringComparer.Ordinal),
            body?.Notes ?? []);
    }

    public static decimal? MainFigure(CheckResult result) => MainFigures.Where(result.Figures.ContainsKey).Select(k => (decimal?)result.Figures[k]).FirstOrDefault();
}
