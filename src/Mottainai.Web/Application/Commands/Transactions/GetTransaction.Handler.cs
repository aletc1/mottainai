using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Transactions;

public sealed class GetTransactionHandler(IAppDbContext db) : IRequestHandler<GetTransaction, ValueTask<Result<TransactionDetailDto>>>
{
    public async ValueTask<Result<TransactionDetailDto>> Handle(GetTransaction request, CancellationToken cancellationToken)
    {
        var row = await db.Transactions.SingleOrDefaultAsync(t => t.Id == request.TransactionId, cancellationToken);
        if (row is null)
        {
            return Result.Fail<TransactionDetailDto>(ErrorKind.NotFound, "transaction-not-found");
        }

        var account = await db.BankAccounts.SingleAsync(a => a.Id == row.BankAccountId, cancellationToken);

        var card = row.CardAccountId is { } cardId ? await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == cardId, cancellationToken) : null;

        var categories = await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken);
        var tags = await TreeStore.LoadAsync(db, TreeKind.Tag, cancellationToken);
        var tagRows = await db.TransactionTags.Where(tt => tt.TransactionId == row.Id).ToListAsync(cancellationToken);

        return Result.Ok(new TransactionDetailDto(
            ListTransactionsHandler.ToDto(row, ListTransactionsHandler.AccountName(account), categories, tags, tagRows, card is null ? null : ListTransactionsHandler.AccountName(card)),
            row.Mcc,
            row.BankTxCode,
            row.BankTxSubCode,
            row.EntryReference,
            row.MovementType.ToString(),
            row.SupersededById,
            row.CreatedAt,
            row.UpdatedAt));
    }
}
