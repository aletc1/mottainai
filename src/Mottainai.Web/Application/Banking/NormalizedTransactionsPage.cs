namespace Mottainai.Web.Application.Banking;

/// <summary>
/// One page. A non-null <paramref name="ContinuationKey"/> means there is another page, even when this one is empty (the sandbox does that). One item that
/// cannot be mapped is listed in <paramref name="Skipped"/> and does not fail the page.
/// </summary>
public sealed record NormalizedTransactionsPage(
    IReadOnlyList<NormalizedTransaction> Transactions,
    string? ContinuationKey,
    IReadOnlyList<SkippedItem> Skipped);
