namespace Mottainai.Web.Application.Accounts;

/// <summary>
/// Users and their external logins (ASP.NET Identity tables, global, no password). The <c>Add*</c> and <c>Remove*</c> members only track the change:
/// the handler saves once, together with the tenant rows, so a person and their membership are created in one transaction. There is deliberately no
/// lookup by e-mail: an account is found by provider and provider key only (docs/decisions/0005).
/// </summary>
public interface IUserAccountStore
{
    Task<Guid?> FindUserIdByLoginAsync(string provider, string providerKey, CancellationToken cancellationToken);

    Task<bool> HasLoginForProviderAsync(Guid userId, string provider, CancellationToken cancellationToken);

    Task<int> CountLoginsAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserSummary>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Creates a user (no password) and returns its id; the login is added with <see cref="AddLogin"/>.</summary>
    Guid AddUser(ExternalIdentity identity);

    void AddLogin(Guid userId, ExternalIdentity identity);

    Task<bool> RemoveLoginAsync(Guid userId, string provider, CancellationToken cancellationToken);

    Task RemoveAllLoginsAsync(Guid userId, CancellationToken cancellationToken);

    Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> IsPlatformAdminAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> AnyPlatformAdminAsync(CancellationToken cancellationToken);

    void AddPlatformAdmin(Guid userId);
}
