using System.Text.Json;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// The US GAAP concepts behind each figure (embedded <c>us-gaap-concepts.json</c>): the candidates are tried in order and the first that has a value for the year supplies it. Debt has no standard
/// total tag, so the builder sums components (<see cref="OfficialYearsBuilder"/>); the map only names the pieces.
/// </summary>
public sealed class ConceptMap
{
    private readonly Dictionary<string, ConceptFigure> _figures;

    private ConceptMap(IReadOnlyList<ConceptFigure> figures)
    {
        Figures = figures;
        _figures = figures.ToDictionary(f => f.Figure, StringComparer.Ordinal);
        Concepts = [.. figures.SelectMany(f => f.Candidates).Select(c => c.Concept).Distinct(StringComparer.Ordinal)];
        ConceptSet = Concepts.ToHashSet(StringComparer.Ordinal);
    }

    public static ConceptMap UsGaap { get; } = LoadEmbedded("us-gaap-concepts.json");

    public IReadOnlyList<ConceptFigure> Figures { get; }

    /// <summary>Every concept any figure uses: what a reader keeps from a company's facts and drops the rest.</summary>
    public IReadOnlyList<string> Concepts { get; }

    public IReadOnlySet<string> ConceptSet { get; }

    public ConceptFigure Figure(string name) => _figures[name];

    public static ConceptMap Parse(Stream json)
    {
        using var document = JsonDocument.Parse(json);
        var figures = new List<ConceptFigure>();
        foreach (var figure in document.RootElement.GetProperty("figures").EnumerateArray())
        {
            var candidates = figure.GetProperty("candidates").EnumerateArray()
                .Select(c => c.ValueKind == JsonValueKind.String
                    ? new ConceptCandidate(c.GetString()!, null)
                    : new ConceptCandidate(c.GetProperty("concept").GetString()!, c.TryGetProperty("flag", out var flag) ? flag.GetString() : null))
                .ToList();
            figures.Add(new ConceptFigure(figure.GetProperty("figure").GetString()!, figure.GetProperty("period").GetString()!, figure.GetProperty("unit").GetString()!, candidates));
        }

        return new ConceptMap(figures);
    }

    private static ConceptMap LoadEmbedded(string name)
    {
        using var stream = typeof(ConceptMap).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{name} is not embedded.");

        return Parse(stream);
    }
}
