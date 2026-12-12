namespace Mottainai.Web.Application.Accounts;

public sealed record UserSummary(Guid Id, string? DisplayName, string? Email, IReadOnlyList<string> Providers);
