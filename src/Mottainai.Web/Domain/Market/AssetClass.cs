namespace Mottainai.Web.Domain.Market;

/// <summary>What an instrument is for the explorer and the asset page. Derived (by rule, seed or hand), separate from the raw type the catalogue states.</summary>
public enum AssetClass
{
    Stock,
    Etp,
    Crypto,
    Index,
    Commodity,
    Cash,
    Other,
}
