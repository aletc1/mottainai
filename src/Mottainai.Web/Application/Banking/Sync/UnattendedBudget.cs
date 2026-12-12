using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// The bank's limit on accesses made without a person present, counted per connection over a rolling 24 hours (docs/sync.md). A run is one access per endpoint per account, whatever its pages.
/// What counts: a run that was marked <c>Unattended</c> when it was taken (scheduled, a retry, a resumed run, one a family Owner started for somebody else, or one whose PSU headers the bank
/// rejected), and a scheduled or retry run still waiting, which will be. A manual run by the connection's owner, sent with their PSU headers, does not count. Runs inside a tenant scope.
/// </summary>
public sealed class UnattendedBudget(IAppDbContext db, ISyncSettings settings, TimeProvider clock)
{
    public async Task<int> UsedAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        var since = clock.GetUtcNow().AddHours(-24);

        return await db.SyncRuns.CountAsync(
            r => r.BankConnectionId == connectionId
                 && r.StartedAt > since
                 && (r.Unattended
                     || ((r.Status == SyncRunStatus.Queued || r.Status == SyncRunStatus.Running) && (r.Trigger == SyncTrigger.Scheduled || r.Trigger == SyncTrigger.Retry))),
            cancellationToken);
    }

    public async Task<bool> HasRoomAsync(Guid connectionId, CancellationToken cancellationToken) => await UsedAsync(connectionId, cancellationToken) < settings.UnattendedDailyLimit;
}
