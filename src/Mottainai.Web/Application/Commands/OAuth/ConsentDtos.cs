namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary>
/// <c>Name</c> is self-asserted by the client: shown as such, never as proof of who it is. <c>IdentifiedBy</c> is the host of a metadata-document client id (null for
/// other clients). <c>RedirectHost</c> is where the person will be sent back to; for a dynamically registered client this, not the name, is what identifies it.
/// </summary>
public sealed record ConsentClientDto(string Name, string Source, string? IdentifiedBy, string RedirectHost);

public sealed record ConsentFamilyDto(string Name);

public sealed record ConsentScopeDto(string Name, bool Required);

/// <summary><c>StaysConnected</c>: the client asked to refresh its access without asking again (<c>offline_access</c>). It is not a choice on the screen, but it is said.</summary>
public sealed record ConsentContextDto(ConsentClientDto Client, ConsentFamilyDto Family, IReadOnlyList<ConsentScopeDto> Scopes, bool StaysConnected, bool Unverified);

/// <summary>The ticket goes into a cookie set by the controller; only the redirect is sent to the SPA.</summary>
public sealed record ApprovedConsent(string Ticket, string Redirect);

public sealed record DeniedConsent(string Redirect);
