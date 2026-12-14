using Mottainai.Web.Application.Market.Official;

namespace Mottainai.UnitTests.Application.Market.Official;

/// <summary>Invented facts shaped like the SEC's companyfacts, for the tests of the year builder.</summary>
internal sealed class FactBuilder
{
    private readonly Dictionary<string, List<OfficialFact>> _facts = new(StringComparer.Ordinal);

    public bool UsGaap { get; set; } = true;

    public bool Ifrs { get; set; }

    /// <summary>An annual flow (the year ending <paramref name="end"/>) stated in the filing <paramref name="accession"/>.</summary>
    public FactBuilder Flow(string concept, DateOnly end, decimal value, string accession, string filed, string form = "10-K", string unit = "USD", int days = 364) =>
        Add(concept, end.AddDays(-days), end, value, accession, filed, form, unit);

    public FactBuilder Instant(string concept, DateOnly end, decimal value, string accession, string filed, string form = "10-K", string unit = "USD") =>
        Add(concept, null, end, value, accession, filed, form, unit);

    public FactBuilder Add(string concept, DateOnly? start, DateOnly end, decimal value, string accession, string filed, string form, string unit)
    {
        if (!_facts.TryGetValue(concept, out var list))
        {
            _facts[concept] = list = [];
        }

        list.Add(new OfficialFact(start, end, value, unit, accession, form, DateOnly.Parse(filed, System.Globalization.CultureInfo.InvariantCulture)));

        return this;
    }

    public CompanyFacts Build() => new(_facts.ToDictionary(f => f.Key, f => (IReadOnlyList<OfficialFact>)f.Value, StringComparer.Ordinal), UsGaap, Ifrs);
}
