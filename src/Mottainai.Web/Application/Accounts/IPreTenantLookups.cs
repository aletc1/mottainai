namespace Mottainai.Web.Application.Accounts;

/// <summary>
/// The two lookups that must happen before the tenant is known (a person's membership at sign-in, an invitation by its token hash). The
/// implementation runs them in the system scope on a DbContext of its own and returns plain values, so the handler's context never sees
/// another tenant's rows (docs/decisions/0002: one DbContext per unit of work, never reused across a scope change).
/// </summary>
public interface IPreTenantLookups
{
    Task<MembershipInfo?> FindMembershipAsync(Guid userId, CancellationToken cancellationToken);

    Task<InvitationInfo?> FindInvitationAsync(byte[] tokenHash, CancellationToken cancellationToken);
}
