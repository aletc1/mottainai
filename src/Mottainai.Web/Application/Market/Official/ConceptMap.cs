using System.Text.Json;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// The US GAAP concepts behind each figure (embedded <c>us-gaap-concepts.json</c>): the candidates are tried in order and the first that has a value for the year supplies it. Debt has no standard
/// total tag, so the builder sums components (<see cref="OfficialYearsBuilder"/>); the map only names the pieces.
/// </summary>
public sealed class ConceptMap
{
    private readonly Dictionary<string, ConceptFigure> _figures;

    private ConceptMap(IReadOnlyList<ConceptFigure> figures, int? ifrs18BreakFrom = null)
    {
        Ifrs18BreakFrom = ifrs18BreakFrom;
        Figures = figures;
        _figures = figures.ToDictionary(f => f.Figure, StringComparer.Ordinal);
        Concepts = [.. figures.SelectMany(f => f.Candidates).Select(c => c.Concept).Distinct(StringComparer.Ordinal)];
        ConceptSet = Concepts.ToHashSet(StringComparer.Ordinal);
    }

    public static ConceptMap UsGaap { get; } = LoadEmbedded("us-gaap-concepts.json");

    /// <summary>The IFRS concepts (INV-5 part B): the same figures, read from <c>ifrs-full</c> facts, with the pieces a derivation needs (profit before tax, finance costs).</summary>
    public static ConceptMap Ifrs { get; } = LoadEmbedded("ifrs-concepts.json");

    /// <summary>
    /// What a reader of the SEC's facts keeps: the US GAAP concepts and the IFRS ones (a 20-F filer reports <c>ifrs-full</c> facts to the SEC), the IFRS figures renamed so the two never collide. Only for reading: a company's
    /// accounts are built with <see cref="UsGaap"/> or <see cref="Ifrs"/>, whichever taxonomy it reports in (<see cref="For"/>).
    /// </summary>
    public static ConceptMap SecReading { get; } = new([.. UsGaap.Figures, .. Ifrs.Figures.Select(f => f with { Figure = "ifrs:" + f.Figure })]);

    /// <summary>The map to build a company's accounts with: IFRS only when it reports nothing in US GAAP.</summary>
    public static ConceptMap For(CompanyFacts facts) => facts.HasIfrs && !facts.HasUsGaap ? Ifrs : UsGaap;

    /// <summary>The first fiscal year in which IFRS 18 defines the operating result differently (a break in the series, flagged); null where it does not apply.</summary>
    public int? Ifrs18BreakFrom { get; }

    public IReadOnlyList<ConceptFigure> Figures { get; }

    /// <summary>Every concept any figure uses: what a reader keeps from a company's facts and drops the rest.</summary>
    public IReadOnlyList<string> Concepts { get; }

    public IReadOnlySet<string> ConceptSet { get; }

    public ConceptFigure Figure(string name) => _figures[name];

    public bool Has(string name) => _figures.ContainsKey(name);

    /// <summary>
    /// The same map with an issuer's own (extension) concepts tried first for the figures named, flagged <c>extension</c>: the manual mapping of the largest issuers whose operating result or revenue
    /// is not a standard tag (<c>esef-extension-map.json</c>).
    /// </summary>
    public ConceptMap WithExtensions(IEnumerable<(string Figure, string Concept)> extensions)
    {
        var extra = extensions.Where(e => _figures.ContainsKey(e.Figure)).GroupBy(e => e.Figure).ToDictionary(g => g.Key, g => g.Select(e => new ConceptCandidate(e.Concept, "extension")).ToList());
        if (extra.Count == 0)
        {
            return this;
        }

        return new ConceptMap([.. Figures.Select(f => extra.TryGetValue(f.Figure, out var own) ? f with { Candidates = [.. own, .. f.Candidates] } : f)], Ifrs18BreakFrom);
    }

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

        return new ConceptMap(figures, document.RootElement.TryGetProperty("ifrs18BreakFrom", out var from) && from.ValueKind == JsonValueKind.Number ? from.GetInt32() : null);
    }

    private static ConceptMap LoadEmbedded(string name)
    {
        using var stream = typeof(ConceptMap).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{name} is not embedded.");

        return Parse(stream);
    }
}
