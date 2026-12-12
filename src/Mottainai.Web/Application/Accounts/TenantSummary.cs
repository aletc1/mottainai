namespace Mottainai.Web.Application.Accounts;

/// <summary>What the platform administrator sees of a family: metadata only, never financial data.</summary>
public sealed record TenantSummary(Guid Id, string Name, DateTimeOffset CreatedAt, int MemberCount, int PendingInvitations);
