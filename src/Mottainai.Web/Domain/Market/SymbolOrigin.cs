namespace Mottainai.Web.Domain.Market;

/// <summary>Where a provider symbol came from. Manual wins over Seed, which wins over Figi.</summary>
public enum SymbolOrigin
{
    Figi,
    Seed,
    Manual,
}
