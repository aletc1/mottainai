namespace Mottainai.Web.Application.Banking.Import;

/// <summary>What <see cref="TransactionUpsert.Plan"/> needs to know about the window the bank answered for (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
/// <param name="Now">The instant the run works at: it dates the flags and the cancellations.</param>
/// <param name="PendingFrom">Start of the pending window, or null when the pending request failed: then no pending row is flagged or cancelled.</param>
/// <param name="BookedFrom">Start of the incremental booked window, or null after a first import or when the booked fetch did not complete: then no booked row is flagged as missing.</param>
/// <param name="PendingCancelAfterDays">Days a pending row stays missing before it is cancelled.</param>
public sealed record ReconcileSettings(DateTimeOffset Now, DateOnly? PendingFrom, DateOnly? BookedFrom = null, int PendingCancelAfterDays = 10);
