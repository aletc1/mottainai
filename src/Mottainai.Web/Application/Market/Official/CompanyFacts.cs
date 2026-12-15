namespace Mottainai.Web.Application.Market.Official;

/// <summary>What a reader kept of one company's facts: the facts of the mapped concepts by concept name (<c>us-gaap:Revenues</c>), and which taxonomies the company reports in.</summary>
public sealed record CompanyFacts(IReadOnlyDictionary<string, IReadOnlyList<OfficialFact>> ByConcept, bool HasUsGaap, bool HasIfrs)
{
    public static CompanyFacts Empty { get; } = new(new Dictionary<string, IReadOnlyList<OfficialFact>>(), false, false);
}
