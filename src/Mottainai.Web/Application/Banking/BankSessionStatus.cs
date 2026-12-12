namespace Mottainai.Web.Application.Banking;

/// <summary>The answer of <c>GET /sessions/{id}</c>. <paramref name="ProviderStatus"/> keeps the provider's own word for states that map to <see cref="BankSessionState.Other"/>.</summary>
public sealed record BankSessionStatus(
    BankSessionState State,
    string ProviderStatus,
    DateTimeOffset? ValidUntil,
    IReadOnlyList<SessionAccountRef> Accounts);
