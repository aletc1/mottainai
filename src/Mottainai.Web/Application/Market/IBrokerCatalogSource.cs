namespace Mottainai.Web.Application.Market;

/// <summary>A list of instruments an investor can reach: the universe of the explorer. One implementation is built (INV-1: Xetra plus the curated seed); another can plug in here later.</summary>
public interface IBrokerCatalogSource
{
    string Name { get; }

    Task<IReadOnlyList<CatalogueEntry>> FetchAsync(CancellationToken cancellationToken);
}
