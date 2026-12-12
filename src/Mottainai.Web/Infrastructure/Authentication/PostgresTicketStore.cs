using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Identity;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>
/// Server-side sessions: the cookie only holds a random id, the (Data-Protected) ticket lives in <c>auth_sessions</c>. A session is revoked by deleting its
/// row. Expiry is sliding (idle) and capped by an absolute maximum that renewal never passes. The table is global (read before any tenant is known), so each
/// operation uses a DbContext of its own and needs no tenant scope.
/// </summary>
public sealed class PostgresTicketStore(IServiceScopeFactory scopes, IDataProtectionProvider protection, IOptions<AuthOptions> options, TimeProvider clock) : ITicketStore
{
    private readonly IDataProtector _protector = protection.CreateProtector("Mottainai.SessionTicket");

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var userId = UserIdOf(ticket) ?? throw new InvalidOperationException("A session ticket needs a user id.");
        var now = clock.GetUtcNow();
        var absolute = now.AddDays(options.Value.SessionAbsoluteDays);

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        // Housekeeping on the way: this person's expired sessions go.
        db.AuthSessions.RemoveRange(await db.AuthSessions.Where(s => s.UserId == userId && (s.ExpiresAt <= now || s.AbsoluteExpiresAt <= now)).ToListAsync());

        var id = Base64Url(RandomNumberGenerator.GetBytes(32));
        db.AuthSessions.Add(new AuthSession
        {
            Id = id,
            UserId = userId,
            Ticket = Protect(ticket),
            CreatedAt = now,
            ExpiresAt = Earlier(ticket.Properties.ExpiresUtc ?? now.AddDays(options.Value.SessionIdleDays), absolute),
            AbsoluteExpiresAt = absolute,
        });
        await db.SaveChangesAsync();

        return id;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        var session = await db.AuthSessions.SingleOrDefaultAsync(s => s.Id == key);
        if (session is null)
        {
            return;
        }

        session.Ticket = Protect(ticket);
        session.ExpiresAt = Earlier(ticket.Properties.ExpiresUtc ?? clock.GetUtcNow().AddDays(options.Value.SessionIdleDays), session.AbsoluteExpiresAt);
        await db.SaveChangesAsync();
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        var session = await db.AuthSessions.SingleOrDefaultAsync(s => s.Id == key);
        if (session is null)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        if (session.ExpiresAt <= now || session.AbsoluteExpiresAt <= now)
        {
            db.AuthSessions.Remove(session);
            await db.SaveChangesAsync();
            return null;
        }

        try
        {
            return TicketSerializer.Default.Deserialize(_protector.Unprotect(session.Ticket));
        }
        catch (CryptographicException)
        {
            // Keys changed under the session (never expected: they are persisted). Treat it as signed out.
            return null;
        }
    }

    public async Task RemoveAsync(string key)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        var session = await db.AuthSessions.SingleOrDefaultAsync(s => s.Id == key);
        if (session is not null)
        {
            db.AuthSessions.Remove(session);
            await db.SaveChangesAsync();
        }
    }

    private byte[] Protect(AuthenticationTicket ticket) => _protector.Protect(TicketSerializer.Default.Serialize(ticket));

    private static Guid? UserIdOf(AuthenticationTicket ticket) =>
        Guid.TryParse(ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static DateTimeOffset Earlier(DateTimeOffset a, DateTimeOffset b) => a <= b ? a : b;

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
