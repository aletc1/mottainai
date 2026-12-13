namespace Mottainai.Web.Application.Commands.Market;

public sealed record CatalogueDto(string Source, string RawType, string? SectorText, string? Country, string? Issuer, IReadOnlyList<string> Indices, IReadOnlyList<string> Derivatives, DateTimeOffset FetchedAt);
