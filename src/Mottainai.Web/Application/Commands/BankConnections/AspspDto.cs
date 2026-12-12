namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed record AspspDto(string Name, string Country, string? LogoUrl, IReadOnlyList<string> PsuTypes, int? MaximumConsentDays, bool RequiresPsuHeaders);
