namespace Mottainai.Web.Application.Market;

/// <summary>
/// The legal-entity identifier (LEI) of the issuer of each ISIN, which is what groups the share classes of one company. GLEIF publishes the ISIN to LEI relationship as a file (CC0), so one
/// call answers for the whole catalogue. Fails with a <see cref="MarketSourceException"/> carrying a technical code.
/// </summary>
public interface IIssuerLeiSource
{
    /// <summary>The LEI of each ISIN of <paramref name="isins"/> that the file knows. An ISIN it does not know is absent.</summary>
    Task<IReadOnlyDictionary<string, string>> GetLeisAsync(IReadOnlySet<string> isins, CancellationToken cancellationToken);
}
