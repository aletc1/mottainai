namespace Mottainai.Web.Application.Market;

public interface IAssetDescriptionSource
{
    /// <summary>The Spanish summary (English when there is none), found through the Wikidata ISIN property or a curated Wikidata id; <c>null</c> when there is none.</summary>
    Task<AssetDescription?> GetAsync(string? isin, string? wikidataId, CancellationToken cancellationToken);
}
