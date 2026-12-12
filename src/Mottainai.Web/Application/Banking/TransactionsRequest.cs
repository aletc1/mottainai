namespace Mottainai.Web.Application.Banking;

/// <summary>One page request. A non-null <see cref="ContinuationKey"/> asks for the page after the one that returned it.</summary>
public sealed record TransactionsRequest(
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    TransactionsStrategy Strategy = TransactionsStrategy.Default,
    BankTransactionStatusFilter? Status = null,
    string? ContinuationKey = null);
