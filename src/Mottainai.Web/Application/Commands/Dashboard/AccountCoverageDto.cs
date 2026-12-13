namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// How far back one account's imported history reaches: its first and last booked movement (null for an account with none yet). The name fields are those of the accounts page, masked IBAN included, so the
/// screen can label it the same way; nothing of the movements themselves.
/// </summary>
public sealed record AccountCoverageDto(Guid AccountId, string? DisplayName, string? Name, string? Product, string? IbanMasked, DateOnly? First, DateOnly? Last);
