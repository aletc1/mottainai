namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary>
/// <c>Name</c> is self-asserted by the client: shown as such, never as proof of who it is. <c>IdentifiedBy</c> is the host of a metadata-document client id (null for
/// other clients). <c>RedirectHost</c> is where the person will be sent back to; for a dynamically registered client this, not the name, is what identifies it.
/// </summary>
public sealed record ConsentClientDto(string Name, string Source, string? IdentifiedBy, string RedirectHost);
