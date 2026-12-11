namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>A bank as listed by <c>GET /aspsps</c>. <c>MaximumConsentValidity</c> is in seconds.</summary>
public sealed record Aspsp(
    string Name,
    string Country,
    int? MaximumConsentValidity,
    IReadOnlyList<string>? PsuTypes,
    IReadOnlyList<string>? RequiredPsuHeaders);
