namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>Query of <c>GET /accounts/{uid}/transactions</c>. <c>Strategy</c> is <c>default</c> or <c>longest</c>.</summary>
public sealed record TransactionsQuery(
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    string? Strategy = null,
    string? Status = null,
    string? ContinuationKey = null);
