using System.Linq.Expressions;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Cards;

public sealed class DeleteCardHandler(IAppDbContext db, CardChargeLinker linker, ICurrentUser current, TimeProvider clock) : IRequestHandler<DeleteCard, ValueTask<Result>>
{
    private const int Batch = 1000;

    public async ValueTask<Result> Handle(DeleteCard request, CancellationToken cancellationToken)
    {
        var card = await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == request.CardId && a.BankConnectionId == null, cancellationToken);
        if (card is null)
        {
            return Result.Fail(ErrorKind.NotFound, "card-account-not-found");
        }

        // Deleting destroys imported movements: a family Owner only. Being a holder is no gate, because any member can edit who holds an account.
        if (!current.IsOwner)
        {
            return Result.Fail(ErrorKind.Forbidden, "not-allowed");
        }

        foreach (var charge in await db.Transactions.Where(t => t.CardAccountId == card.Id).ToListAsync(cancellationToken))
        {
            charge.CardAccountId = null;
        }

        await db.SaveChangesAsync(cancellationToken);

        // Nothing cascades from a movement: its history and tags go first. Raw SQL and bulk deletes are banned on tenant data, so in batches through the context.
        var movements = db.Transactions.Where(t => t.BankAccountId == card.Id).Select(t => t.Id);
        await RemoveAsync(db.ChangeSetItems, i => movements.Contains(i.TransactionId), cancellationToken);
        await RemoveAsync(db.TransactionTags, t => movements.Contains(t.TransactionId), cancellationToken);
        await RemoveAsync(db.Transactions, t => t.BankAccountId == card.Id, cancellationToken);
        db.BankAccountHolders.RemoveRange(await db.BankAccountHolders.Where(h => h.BankAccountId == card.Id).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        db.BankAccounts.Remove(card);
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "bank_card.deleted", clock.GetUtcNow(), nameof(BankAccount), card.Id.ToString(), new { }));
        await db.SaveChangesAsync(cancellationToken);

        // A charge another card also recognises goes to it.
        await linker.LinkAsync(card.SettlementAccountId, cancellationToken);

        return Result.Ok();
    }

    private async Task RemoveAsync<T>(DbSet<T> set, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken)
        where T : class
    {
        while (true)
        {
            var rows = await set.Where(predicate).Take(Batch).ToListAsync(cancellationToken);
            if (rows.Count == 0)
            {
                return;
            }

            set.RemoveRange(rows);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
