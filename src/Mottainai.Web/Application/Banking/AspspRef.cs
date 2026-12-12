namespace Mottainai.Web.Application.Banking;

/// <summary>A bank (ASPSP) as Enable Banking names it. Country is the ISO 3166 alpha-2 code.</summary>
public sealed record AspspRef(string Name, string Country);
