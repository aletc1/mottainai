using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// What an import decided to do with one account's transactions. <see cref="Insert"/> are new rows, <see cref="Delete"/> are pending rows the bank no longer returns; rows updated in place
/// are not listed (they are tracked entities, changed where they stand). <see cref="New"/> is the number of rows inserted and <see cref="Updated"/> the ones whose content changed.
/// </summary>
public sealed class TransactionUpsertPlan
{
    public List<Transaction> Insert { get; } = [];

    public List<Transaction> Delete { get; } = [];

    public int New { get; set; }

    public int Updated { get; set; }
}
