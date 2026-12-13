using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Consent tickets in PostgreSQL. The cookie holds 256 random bits; the table holds their SHA-256, so reading the table never yields a usable ticket. Spending is
/// delete-and-save: when two requests race, the loser's delete touches no row and throws, so exactly one wins. Each call has a DI scope (and so a DbContext) of its own.
/// </summary>
public sealed class ConsentTickets(IServiceScopeFactory scopes, TimeProvider clock) : IConsentTickets
{
    public async Task<string> CreateAsync(ConsentGrant grant, CancellationToken cancellationToken)
    {
        var value = Base64Url(RandomNumberGenerator.GetBytes(32));
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        // Expired rows of this person are swept here so the table never grows.
        var now = clock.GetUtcNow();
        db.OAuthConsentTickets.RemoveRange(await db.OAuthConsentTickets.Where(t => t.UserId == grant.UserId && t.ExpiresAt < now).ToListAsync(cancellationToken));
        db.OAuthConsentTickets.Add(new OAuthConsentTicket
        {
            Id = Hash(value),
            UserId = grant.UserId,
            BoundTenantId = grant.TenantId,
            ClientId = grant.ClientId,
            RedirectUri = grant.RedirectUri,
            CodeChallenge = grant.CodeChallenge,
            Scopes = string.Join(' ', grant.Scopes),
            ExpiresAt = now + ConsentTicketCookie.Lifetime,
        });
        await db.SaveChangesAsync(cancellationToken);
        return value;
    }

    public async Task<ConsentGrant?> ConsumeAsync(string ticket, CancellationToken cancellationToken)
    {
        if (ticket.Length is 0 or > 128)
        {
            return null;
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var row = await db.OAuthConsentTickets.FirstOrDefaultAsync(t => t.Id == Hash(ticket), cancellationToken);
        if (row is null)
        {
            return null;
        }

        db.OAuthConsentTickets.Remove(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        return row.ExpiresAt < clock.GetUtcNow()
            ? null
            : new ConsentGrant(row.UserId, row.BoundTenantId, row.ClientId, row.RedirectUri, row.CodeChallenge, row.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
