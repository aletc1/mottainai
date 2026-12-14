namespace Mottainai.Web.Domain.Market;

/// <summary>Where a sector and industry came from, in order of precedence: a person's correction beats Yahoo's labels, which beat SIC (US filers, INV-5), which beats Wikidata.</summary>
public enum ClassificationOrigin
{
    Manual,
    Yahoo,
    Sic,
    Wikidata,
}
