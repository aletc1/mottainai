namespace Mottainai.Web.Application.Market;

public interface ISymbolResolver
{
    /// <summary>The listings of each ISIN, in the order given (an empty list when the ISIN is unknown).</summary>
    Task<IReadOnlyList<IReadOnlyList<FigiListing>>> ResolveIsinsAsync(IReadOnlyList<string> isins, CancellationToken cancellationToken);
}
