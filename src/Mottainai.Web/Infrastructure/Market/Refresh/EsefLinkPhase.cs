using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Ties a stock to the company the register lists for its issuer (INV-5 part B): the issuer's LEI (from GLEIF) is the company's identifier, so the match is exact, never by name. A stock already tied
/// (by a person, or to an SEC company) keeps its tie. Share classes of one issuer share the LEI and so the company.
/// </summary>
public sealed class EsefLinkPhase(IServiceScopeFactory scopes, TimeProvider clock)
{
    public async Task<PhaseResult> RunAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();
        var companies = await db.OfficialCompanies.AsNoTracking().Where(c => c.Source == MarketSources.Esef).Select(c => new { c.Id, c.Identifier }).ToDictionaryAsync(c => c.Identifier, c => c.Id, StringComparer.Ordinal, cancellationToken);
        var unlinked = await db.MarketInstruments.Where(i => i.IsActive && i.AssetClass == AssetClass.Stock && i.OfficialCompanyId == null && i.IssuerLei != null).ToListAsync(cancellationToken);
        var linked = 0;
        foreach (var instrument in unlinked)
        {
            if (companies.TryGetValue(instrument.IssuerLei!.Trim().ToUpperInvariant(), out var company))
            {
                (instrument.OfficialCompanyId, instrument.OfficialLinkOrigin, instrument.UpdatedAt) = (company, OfficialLinkOrigin.Lei, now);
                linked++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return new PhaseResult(unlinked.Count, linked, 0);
    }
}
