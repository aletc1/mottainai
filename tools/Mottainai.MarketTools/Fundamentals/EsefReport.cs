namespace Mottainai.MarketTools.Fundamentals;

/// <summary>The non-dimensional facts of one xBRL-JSON report, by concept and unit, plus how many concepts are the issuer's own extension.</summary>
internal sealed class EsefReport
{
    public Dictionary<string, List<(string Unit, List<FactEntry> Facts)>> ByConcept { get; } = new(StringComparer.Ordinal);

    public HashSet<string> ExtensionConcepts { get; } = new(StringComparer.Ordinal);

    public int NonDimensionalFacts { get; set; }

    public int ExtensionFacts { get; set; }

    public string? Currency { get; set; }

    public string? ExtensionPrefix { get; set; }

    public List<(string Concept, DateOnly? Start, DateOnly End)> ExtensionDurationFacts { get; } = [];

    public List<(string Unit, List<FactEntry> Facts)> Read(string concept) => ByConcept.GetValueOrDefault(concept) ?? [];
}
