namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>Body of <c>POST /sessions</c>.</summary>
public sealed record SessionResponse(string SessionId, IReadOnlyList<SessionAccount> Accounts);
