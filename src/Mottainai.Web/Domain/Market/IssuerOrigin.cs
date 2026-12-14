namespace Mottainai.Web.Domain.Market;

/// <summary>Where an instrument's issuer LEI came from: GLEIF's weekly ISIN-LEI file, or a person in /admin (which the file never overwrites).</summary>
public enum IssuerOrigin
{
    Gleif,
    Manual,
}
