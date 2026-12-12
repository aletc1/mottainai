using Mottainai.Web.Application.Accounts;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>The signed-in person, fixed by the test (the real one comes from the session cookie).</summary>
public sealed class TestCurrentUser(Guid? userId, Guid? tenantId, bool isOwner = true) : ICurrentUser
{
    public Guid? UserId { get; } = userId;

    public Guid? TenantId { get; } = tenantId;

    public bool IsOwner { get; } = isOwner;
}
