using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// The only classification S7 does: what the sign of a movement says, income or expense. It handles the ids it is given and, so a failed run heals itself, every row of the account that has no
/// type yet. A row with a <c>ClassificationSource</c> (a person or a rule decided it) and a type that is anything else (a transfer, a refund, a saving, a debt payment) are never touched. Idempotent.
/// </summary>
public sealed class MovementTypeStep(IAppDbContext db) : IPostSyncStep
{
    private const int Chunk = 1000;

    public async Task ApplyAsync(Guid accountId, IReadOnlyCollection<Guid> transactionIds, Guid? syncRunId, CancellationToken cancellationToken)
    {
        var undecided = new[] { MovementType.Unknown, MovementType.Income, MovementType.Expense };
        foreach (var ids in transactionIds.Chunk(Chunk).DefaultIfEmpty([]))
        {
            var rows = await db.Transactions
                .Where(t => t.BankAccountId == accountId && t.ClassificationSource == null && undecided.Contains(t.MovementType) && (ids.Contains(t.Id) || t.MovementType == MovementType.Unknown))
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                var expected = row.Amount.Amount < 0 ? MovementType.Expense : MovementType.Income;
                if (row.MovementType != expected)
                {
                    row.MovementType = expected;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
