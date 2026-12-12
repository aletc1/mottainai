namespace Mottainai.Web.Application.Commands.Members;

public sealed record MemberDto(Guid UserId, string? DisplayName, string? Email, string Role, IReadOnlyList<string> Providers, DateTimeOffset Since, bool IsCurrent);
