namespace Mottainai.Web.Application.Classification;

/// <summary>One movement a change would change: its classification now and after, with what the summaries need (amount, currency and date).</summary>
public sealed record PlannedChange(Guid TransactionId, ClassificationState Before, ClassificationState After, decimal Amount, string Currency, DateOnly BookingDate);
