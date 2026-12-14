namespace Mottainai.Web.Domain.Market;

/// <summary>
/// The region of a stock, from its <b>home market</b> (never from its ISIN: a Cayman company listed in Hong Kong is Asia-Pacific). Europe is the EU and EEA, the United Kingdom and
/// Switzerland. <c>Other</c> is a market the table knows to be none of the others (or does not know).
/// </summary>
public enum HomeRegion
{
    US,
    Europe,
    Japan,
    AsiaPacific,
    Canada,
    Other,
}
