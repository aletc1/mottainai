using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Identity;

public sealed class SessionRevoker(MottainaiDbContext db) : ISessionRevoker
{
    public async Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken) =>
        db.AuthSessions.RemoveRange(await db.AuthSessions.Where(s => s.UserId == userId).ToListAsync(cancellationToken));
}
