using Mottainai.Web.Application.Market;

namespace Mottainai.IntegrationTests.Market;

/// <summary>An in-memory Wikidata: the industry items a test gives each ISIN, and the ISINs that were asked about. Invented Q-numbers.</summary>
internal sealed class FakeWikidata : IWikidataIndustrySource
{
    public Dictionary<string, string[]> Industries { get; } = new(StringComparer.Ordinal);

    public List<string> Asked { get; } = [];

    public string? FailWith { get; set; }

    public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetIndustriesAsync(IReadOnlyList<string> isins, CancellationToken cancellationToken)
    {
        if (FailWith is { } code)
        {
            throw new MarketSourceException("wikidata-query", code);
        }

        Asked.AddRange(isins);

        return Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<string>>>(isins.Where(Industries.ContainsKey).ToDictionary(i => i, i => (IReadOnlyList<string>)Industries[i], StringComparer.Ordinal));
    }
}
