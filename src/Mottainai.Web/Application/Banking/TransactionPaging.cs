using System.Runtime.CompilerServices;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.Web.Application.Banking;

/// <summary>
/// Walks every page of an account's transactions. It follows <c>continuation_key</c> until it is null whatever a page contains (a page can be empty and
/// still have a key), stops at <see cref="MaxPages"/> and refuses a key that comes back, so a misbehaving bank cannot loop forever.
/// </summary>
public static class TransactionPaging
{
    public const int MaxPages = 500;

    public static async IAsyncEnumerable<NormalizedTransactionsPage> ReadAllAsync(
        IBankDataProvider provider,
        BankCall context,
        string accountUid,
        TransactionsRequest first,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var request = first;
        for (var page = 1; ; page++)
        {
            var result = await provider.GetTransactionsPageAsync(context, accountUid, request, ct);
            yield return result;

            if (string.IsNullOrEmpty(result.ContinuationKey))
            {
                yield break;
            }

            if (!seen.Add(result.ContinuationKey))
            {
                throw new ProviderErrorException(new BankErrorDetails("transactions", Aspsp: context.Aspsp), "REPEATED_CONTINUATION_KEY");
            }

            if (page >= MaxPages)
            {
                throw new ProviderErrorException(new BankErrorDetails("transactions", Aspsp: context.Aspsp), "TOO_MANY_PAGES");
            }

            request = request with { ContinuationKey = result.ContinuationKey };
        }
    }
}
