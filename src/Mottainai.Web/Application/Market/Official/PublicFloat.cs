namespace Mottainai.Web.Application.Market.Official;

/// <summary>The aggregate market value held by non-affiliates (<c>dei:EntityPublicFloat</c>), as of the last day of the second fiscal quarter: the only size a company with no instrument has.</summary>
public sealed record PublicFloat(decimal Value, string Currency, DateOnly AsOf);
