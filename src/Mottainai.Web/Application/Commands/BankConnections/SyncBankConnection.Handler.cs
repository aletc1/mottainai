using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class SyncBankConnectionHandler(IAppDbContext db, ICurrentUser current, ICurrentPsu psu, IImportSignal signal, TimeProvider clock)
    : IRequestHandler<SyncBankConnection, ValueTask<Result<SyncRunSummaryDto>>>
{
    public async ValueTask<Result<SyncRunSummaryDto>> Handle(SyncBankConnection request, CancellationToken cancellationToken)
    {
        var connection = await db.BankConnections.SingleOrDefaultAsync(c => c.Id == request.ConnectionId, cancellationToken);
        if (connection is null)
        {
            return Result.Fail<SyncRunSummaryDto>(ErrorKind.NotFound, "connection-not-found");
        }

        // Like revoking: the connection's owner or a family Owner. Everyone sees the data; not everyone spends somebody else's calls to the bank.
        if (connection.OwnerUserId != current.UserId && !current.IsOwner)
        {
            return Result.Fail<SyncRunSummaryDto>(ErrorKind.Forbidden, "not-allowed");
        }

        var now = clock.GetUtcNow();
        if (!connection.IsUsableAt(now))
        {
            return Result.Fail<SyncRunSummaryDto>(ErrorKind.Conflict, "connection-not-usable");
        }

        // One at a time: a second press while the first is waiting or running would only repeat the same calls to the bank.
        if (await db.SyncRuns.AnyAsync(r => r.BankConnectionId == connection.Id && (r.Status == SyncRunStatus.Queued || r.Status == SyncRunStatus.Running), cancellationToken))
        {
            return Result.Fail<SyncRunSummaryDto>(ErrorKind.Conflict, "import-in-progress");
        }

        var run = new SyncRun { BankConnectionId = connection.Id, Trigger = SyncTrigger.Manual, RequestedByUserId = current.UserId, StartedAt = now, Status = SyncRunStatus.Queued };
        db.SyncRuns.Add(run);
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "sync.manual", now, nameof(BankConnection), connection.Id.ToString(), new { runId = run.Id }));
        await db.SaveChangesAsync(cancellationToken);

        // The PSU headers say who is at the bank's door: only the connection's owner is, so a family Owner syncing it for them sends none.
        signal.Enqueue(run.TenantId, run.Id, connection.OwnerUserId == current.UserId ? psu.Current : null);

        return Result.Ok(new SyncRunSummaryDto(run.Id, run.Status.ToString(), run.Trigger.ToString(), run.StartedAt, null, 0, 0, 0, 0, 0, 0, null));
    }
}
