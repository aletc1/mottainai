namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>What the OIDC handler would do after the sign-in events ran: where it redirects, and whether a session cookie was issued.</summary>
public sealed record ReceivedSignIn(string? Location, bool SignedIn, IReadOnlyList<string> SetCookies);
