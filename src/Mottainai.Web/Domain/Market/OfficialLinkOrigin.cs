namespace Mottainai.Web.Domain.Market;

/// <summary>How an instrument was tied to an official company (INV-5), in the order the matcher tries them. A person's choice is never replaced.</summary>
public enum OfficialLinkOrigin
{
    Manual,
    Lei,
    Figi,
    Ticker,
}
