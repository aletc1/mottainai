namespace Mottainai.Web.Application.Commands.Auth;

/// <summary>What the SPA learns about the session. No tokens and no provider claims, only our own data.</summary>
public sealed record SessionDto(UserDto User, TenantDto? Tenant, string? Role, IReadOnlyList<string> Providers, bool PlatformAdmin);
