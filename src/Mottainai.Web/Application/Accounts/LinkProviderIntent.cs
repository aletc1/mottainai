namespace Mottainai.Web.Application.Accounts;

/// <summary><see cref="UserId"/> is who asked to link; <see cref="SessionUserId"/> is who is signed in when the provider answers. They must match.</summary>
public sealed record LinkProviderIntent(Guid UserId, Guid? SessionUserId) : SignInIntent;
