using DispatchR.Abstractions.Send;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class GetBankConnectionHandler(IAppDbContext db, IMediator mediator, IUserAccountStore users)
    : IRequestHandler<GetBankConnection, ValueTask<Result<BankConnectionDetailDto>>>
{
    private const int RunsShown = 5;

    public async ValueTask<Result<BankConnectionDetailDto>> Handle(GetBankConnection request, CancellationToken cancellationToken)
    {
        var summary = (await mediator.Send(new ListBankConnections(), cancellationToken)).FirstOrDefault(c => c.Id == request.ConnectionId);
        if (summary is null)
        {
            return Result.Fail<BankConnectionDetailDto>(ErrorKind.NotFound, "connection-not-found");
        }

        var links = await db.BankConnectionAccounts.Where(l => l.BankConnectionId == request.ConnectionId).Select(l => l.BankAccountId).ToListAsync(cancellationToken);
        var accounts = await db.BankAccounts.Where(a => links.Contains(a.Id)).OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);
        var holders = await db.BankAccountHolders.Where(h => links.Contains(h.BankAccountId)).ToListAsync(cancellationToken);
        var sourceConnections = await db.BankConnections.Where(c => accounts.Select(a => a.BankConnectionId).Contains((Guid?)c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var people = (await users.GetUsersAsync(holders.Select(h => h.UserId).Concat(sourceConnections.Values.Select(c => c.OwnerUserId)).Distinct().ToList(), cancellationToken)).ToDictionary(u => u.Id);

        var accountDtos = accounts.Select(a =>
        {
            var here = a.BankConnectionId == request.ConnectionId;
            var source = a.BankConnectionId is { } sourceId ? sourceConnections.GetValueOrDefault(sourceId) : null;

            return new ConnectionAccountDto(
                a.Id,
                a.DisplayName,
                a.Name,
                a.IbanMasked?.Value,
                a.Currency.Code,
                a.Kind.ToString(),
                a.IsActive,
                holders.Where(h => h.BankAccountId == a.Id).Select(h => new AccountHolderDto(h.UserId, people.GetValueOrDefault(h.UserId)?.DisplayName, h.Share)).ToList(),
                here,
                here ? null : a.BankConnectionId,
                here || source is null ? null : people.GetValueOrDefault(source.OwnerUserId)?.DisplayName);
        }).ToList();

        var runs = await db.SyncRuns.Where(r => r.BankConnectionId == request.ConnectionId).OrderByDescending(r => r.StartedAt).Take(RunsShown).ToListAsync(cancellationToken);
        var runIds = runs.Select(r => r.Id).ToList();
        var rows = await db.SyncRunAccounts.Where(r => runIds.Contains(r.SyncRunId)).ToListAsync(cancellationToken);
        var names = (await db.BankAccounts.Where(a => rows.Select(r => r.BankAccountId).Contains(a.Id)).ToListAsync(cancellationToken)).ToDictionary(a => a.Id);

        var runDtos = runs.Select(r => new SyncRunDetailDto(
            r.Id,
            r.Status.ToString(),
            r.Trigger.ToString(),
            r.StartedAt,
            r.FinishedAt,
            r.Attempt,
            r.TxNew,
            r.TxUpdated,
            r.TxSkipped,
            r.TxReconciled,
            r.TxCancelled,
            r.TxMissing,
            r.ErrorCode,
            rows.Where(x => x.SyncRunId == r.Id).OrderBy(x => x.StartedAt).Select(x =>
            {
                var account = names.GetValueOrDefault(x.BankAccountId);

                return new SyncRunAccountDto(
                    x.BankAccountId,
                    account?.DisplayName ?? account?.Name ?? account?.Product ?? "",
                    account?.IbanMasked?.Value,
                    x.Status.ToString(),
                    x.TxNew,
                    x.TxUpdated,
                    x.TxSkipped,
                    x.TxReconciled,
                    x.TxCancelled,
                    x.TxMissing,
                    x.OldestBookingDate,
                    x.NewestBookingDate,
                    x.Strategy,
                    x.ErrorCode,
                    x.StartedAt,
                    x.FinishedAt);
            }).ToList())).ToList();

        return Result.Ok(new BankConnectionDetailDto(summary, accountDtos, runDtos));
    }
}
