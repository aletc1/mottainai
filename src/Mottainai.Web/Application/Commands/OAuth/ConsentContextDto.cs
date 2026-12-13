namespace Mottainai.Web.Application.Commands.OAuth;

/// <summary><c>StaysConnected</c>: the client asked to refresh its access without asking again (<c>offline_access</c>). It is not a choice on the screen, but it is said.</summary>
public sealed record ConsentContextDto(ConsentClientDto Client, ConsentFamilyDto Family, IReadOnlyList<ConsentScopeDto> Scopes, bool StaysConnected, bool Unverified);
