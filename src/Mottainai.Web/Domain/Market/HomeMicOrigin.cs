namespace Mottainai.Web.Domain.Market;

/// <summary>Where an instrument's home market came from. Manual wins over Frankfurt, which wins over OpenFIGI, which wins over the guess from the ISIN's country.</summary>
public enum HomeMicOrigin
{
    IsinPrefix,
    Figi,
    Frankfurt,
    Manual,
}
