namespace Mottainai.Web.Application.Market;

/// <summary>
/// Wikidata's industries (property P452) of the companies whose ISIN (P946) it holds, through its public query service (INV-5 part B). Only the scheduled run calls it, in batches. The answer is Wikidata's
/// own items (Q-numbers): the application's taxonomy decides what they mean (<c>WikidataIndustryMap</c>).
/// </summary>
public interface IWikidataIndustrySource
{
    /// <summary>The industry items of each ISIN that has any; an ISIN Wikidata does not know, or knows without an industry, is absent.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetIndustriesAsync(IReadOnlyList<string> isins, CancellationToken cancellationToken);
}
