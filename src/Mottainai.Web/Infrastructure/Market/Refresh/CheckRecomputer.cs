using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Recomputes one stock's checks from the stored tables right away (its page just loaded new history, or it has none yet). As-of is the moment it runs, because no run window applies. It uses the latest weekly run and the current parameters, and writes
/// through <see cref="CheckStore"/> like the night's run. A failure is a logged code, never an exception: it must not fail the page that asked.
/// </summary>
public sealed class CheckRecomputer(IServiceScopeFactory scopes, IOptions<MarketOptions> options, TimeProvider clock, ILogger<CheckRecomputer> logger) : ICheckRecomputer
{
    public async Task RecomputeAsync(Guid instrumentId, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var now = clock.GetUtcNow();
            var context = await CheckInputs.LoadContextAsync(db, now, cancellationToken);
            var inputs = await CheckInputs.LoadInputsAsync(db, [instrumentId], context, cancellationToken);
            if (inputs.Count == 0)
            {
                return;
            }

            var p = options.Value.Checks;
            var latest = await db.CheckRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).Select(r => new { r.ParamsVersion, r.ParamsHash }).FirstOrDefaultAsync(cancellationToken);
            var version = latest is null ? 1 : latest.ParamsVersion + (latest.ParamsHash != p.Hash() ? 1 : 0);
            var results = CheckEngine.Evaluate(inputs[0], p, context.Fx, now);
            await CheckStore.StoreAsync(db, [(instrumentId, results)], null, version, now, now, cancellationToken);
            await ScreenStore.StoreAsync(db, [(instrumentId, InitialScreen.Evaluate(inputs[0], results, p, context.Fx, now))], version, now, now, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            logger.ChecksRefused(instrumentId.ToString("N"), "recompute-failed");
        }
    }
}
