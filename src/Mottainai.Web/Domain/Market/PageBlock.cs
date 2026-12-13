namespace Mottainai.Web.Domain.Market;

/// <summary>A block of the asset page. A block that does not apply to the asset class is hidden; one that applies but has no data says "Sin datos" with the reason.</summary>
public enum PageBlock
{
    Chart,
    Quote,
    Risk,
    Simulator,
    Dividends,
    KeyData,
    About,
    Catalogue,
}
