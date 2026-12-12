namespace Mottainai.Web.Application.Commands.Auth;

/// <summary>The result of an external sign-in. <see cref="TenantId"/> is null for a platform administrator who has no family. <see cref="Reason"/> is a technical code.</summary>
public sealed record SignInResult(SignInOutcome Outcome, Guid? UserId, Guid? TenantId, string? Reason)
{
    public static SignInResult Rejected(string reason) => new(SignInOutcome.Rejected, null, null, reason);
}
