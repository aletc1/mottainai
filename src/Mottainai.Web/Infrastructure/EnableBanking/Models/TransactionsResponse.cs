namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>One page of <c>GET /accounts/{uid}/transactions</c>. A non-null <c>ContinuationKey</c> means there is another page.</summary>
public sealed record TransactionsResponse(string? ContinuationKey, IReadOnlyList<Transaction> Transactions);
