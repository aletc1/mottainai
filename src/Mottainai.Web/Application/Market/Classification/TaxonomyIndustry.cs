namespace Mottainai.Web.Application.Market.Classification;

/// <summary><c>Funnel</c> is <c>included</c>, or <c>excluded-financial</c> / <c>excluded-reit</c>: the groups the ranking leaves out because other metrics suit them.</summary>
public sealed record TaxonomyIndustry(string Code, string Sector, string Es, string En, string Funnel);
