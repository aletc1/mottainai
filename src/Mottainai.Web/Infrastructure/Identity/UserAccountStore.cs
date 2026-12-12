using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Identity;

/// <summary>
/// Users and external logins over the Identity tables, on the request's own DbContext so a person and their membership are saved in one
/// transaction. No password and no e-mail lookup: <c>Email</c> is stored for display and <c>NormalizedEmail</c> is left empty on purpose.
/// </summary>
public sealed class UserAccountStore(MottainaiDbContext db) : IUserAccountStore
{
    public async Task<Guid?> FindUserIdByLoginAsync(string provider, string providerKey, CancellationToken cancellationToken) =>
        await db.UserLogins.Where(l => l.LoginProvider == provider && l.ProviderKey == providerKey).Select(l => (Guid?)l.UserId).FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HasLoginForProviderAsync(Guid userId, string provider, CancellationToken cancellationToken) =>
        db.UserLogins.AnyAsync(l => l.UserId == userId && l.LoginProvider == provider, cancellationToken);

    public Task<int> CountLoginsAsync(Guid userId, CancellationToken cancellationToken) => db.UserLogins.CountAsync(l => l.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<UserSummary>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = await db.Users.Where(u => userIds.Contains(u.Id)).Select(u => new { u.Id, u.DisplayName, u.Email }).ToListAsync(cancellationToken);
        var logins = (await db.UserLogins.Where(l => userIds.Contains(l.UserId)).Select(l => new { l.UserId, l.LoginProvider }).ToListAsync(cancellationToken))
            .GroupBy(l => l.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(l => l.LoginProvider).Order().ToList());

        return users.Select(u => new UserSummary(u.Id, u.DisplayName, u.Email, logins.GetValueOrDefault(u.Id) ?? [])).ToList();
    }

    public Guid AddUser(ExternalIdentity identity)
    {
        var user = new ApplicationUser { DisplayName = identity.DisplayName, Email = identity.Email, SecurityStamp = Guid.NewGuid().ToString("N") };
        user.UserName = user.Id.ToString("D");
        user.NormalizedUserName = user.UserName.ToUpperInvariant();
        db.Users.Add(user);

        return user.Id;
    }

    public void AddLogin(Guid userId, ExternalIdentity identity) =>
        db.UserLogins.Add(new IdentityUserLogin<Guid> { LoginProvider = identity.Provider, ProviderKey = identity.Key, ProviderDisplayName = identity.Provider, UserId = userId });

    public async Task<bool> RemoveLoginAsync(Guid userId, string provider, CancellationToken cancellationToken)
    {
        var logins = await db.UserLogins.Where(l => l.UserId == userId && l.LoginProvider == provider).ToListAsync(cancellationToken);
        db.UserLogins.RemoveRange(logins);

        return logins.Count > 0;
    }

    public async Task RemoveAllLoginsAsync(Guid userId, CancellationToken cancellationToken) =>
        db.UserLogins.RemoveRange(await db.UserLogins.Where(l => l.UserId == userId).ToListAsync(cancellationToken));

    public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is not null)
        {
            db.Users.Remove(user);
        }
    }

    public Task<bool> IsPlatformAdminAsync(Guid userId, CancellationToken cancellationToken) => db.PlatformAdmins.AnyAsync(a => a.UserId == userId, cancellationToken);

    public Task<bool> AnyPlatformAdminAsync(CancellationToken cancellationToken) => db.PlatformAdmins.AnyAsync(cancellationToken);

    public void AddPlatformAdmin(Guid userId) => db.PlatformAdmins.Add(new PlatformAdmin { UserId = userId, GrantedAt = DateTimeOffset.UtcNow });
}
