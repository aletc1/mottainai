namespace Mottainai.Web.Application.Commands.Auth;

public sealed record UserDto(Guid Id, string? DisplayName, string? Email);
