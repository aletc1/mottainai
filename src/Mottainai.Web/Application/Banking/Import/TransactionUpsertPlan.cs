using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// What an import decided to do with one account's transactions. <see cref="Insert"/> are new rows; rows changed in place (updated, flagged, cancelled, superseded) are tracked entities and are
/// not listed. Nothing is ever deleted (docs/decisions/0008-pending-booked-reconciliation.md). <see cref="New"/> is the rows inserted, <see cref="Updated"/> the ones whose content changed,
/// <see cref="Reconciled"/> the pending ones a booked one replaced, <see cref="Cancelled"/> the pending ones that never booked and <see cref="Missing"/> the booked ones the bank stopped returning.
/// </summary>
public sealed class TransactionUpsertPlan
{
    public List<Transaction> Insert { get; } = [];

    /// <summary>Each pending row that a booked one replaced, for the audit trail.</summary>
    public List<PendingMatch> Reconciliations { get; } = [];

    /// <summary>The booked rows that are new, changed or the result of a reconciliation, for the post-sync hook.</summary>
    public List<Transaction> ChangedBooked { get; } = [];

    public int New { get; set; }

    public int Updated { get; set; }

    public int Reconciled { get; set; }

    public int Cancelled { get; set; }

    public int Missing { get; set; }
}
