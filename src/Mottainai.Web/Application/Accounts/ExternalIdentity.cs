namespace Mottainai.Web.Application.Accounts;

/// <summary>
/// Who the provider says signed in, reduced to what we use. <see cref="Key"/> identifies the person at that provider (<c>sub</c> for Google,
/// <c>tid:oid</c> for Microsoft) and is the only thing an account is ever matched by. E-mail and name are display data.
/// </summary>
public sealed record ExternalIdentity(
    string Provider,
    string Key,
    string? Email,
    bool EmailVerified,
    string? DisplayName,
    string? MicrosoftTenantId);
