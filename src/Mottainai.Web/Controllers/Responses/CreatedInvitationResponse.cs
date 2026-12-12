namespace Mottainai.Web.Controllers.Responses;

/// <summary><see cref="Link"/> carries the secret in its fragment (<c>#token</c>), which a browser never sends to a server. It is shown once.</summary>
public sealed record CreatedInvitationResponse(Guid Id, string Role, DateTimeOffset ExpiresAt, string Link);
