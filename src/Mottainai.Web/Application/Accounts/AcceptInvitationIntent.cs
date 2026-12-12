namespace Mottainai.Web.Application.Accounts;

public sealed record AcceptInvitationIntent(string Token) : SignInIntent;
