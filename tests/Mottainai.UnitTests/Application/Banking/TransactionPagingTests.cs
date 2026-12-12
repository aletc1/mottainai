using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.UnitTests.Application.Banking;

public class TransactionPagingTests
{
    private static readonly BankCall Context = new(new BankConnector("app", "key"), new AspspRef("Bank", "ES"));

    private static NormalizedTransactionsPage Page(string? key) => new([], key, []);

    [Fact]
    public async Task ReadAll_FollowsTheKeyUntilItIsNull_EvenThroughEmptyPages()
    {
        var provider = new FakeBankDataProvider(Page("k1"), Page("k2"), Page(null));

        var pages = await Collect(provider);

        pages.Count.ShouldBe(3);
        provider.Requests.Select(r => r.ContinuationKey).ShouldBe([null, "k1", "k2"]);
    }

    [Fact]
    public async Task ReadAll_KeepsTheOriginalQueryOnEveryPage()
    {
        var provider = new FakeBankDataProvider(Page("k1"), Page(null));
        var first = new TransactionsRequest(new DateOnly(2025, 1, 1), Strategy: TransactionsStrategy.Default);

        await Collect(provider, first);

        provider.Requests.ShouldAllBe(r => r.DateFrom == new DateOnly(2025, 1, 1));
    }

    [Fact]
    public async Task ReadAll_WhenAKeyComesBack_Throws()
    {
        var provider = new FakeBankDataProvider(Page("k1"), Page("k1"));

        var exception = await Should.ThrowAsync<ProviderErrorException>(() => Collect(provider));

        exception.Reason.ShouldBe("REPEATED_CONTINUATION_KEY");
    }

    [Fact]
    public async Task ReadAll_StopsAtThePageCap()
    {
        var pages = Enumerable.Range(0, TransactionPaging.MaxPages + 1).Select(i => Page($"k{i}")).ToArray();
        var provider = new FakeBankDataProvider(pages);

        var exception = await Should.ThrowAsync<ProviderErrorException>(() => Collect(provider));

        exception.Reason.ShouldBe("TOO_MANY_PAGES");
        provider.Requests.Count.ShouldBe(TransactionPaging.MaxPages);
    }

    private static async Task<List<NormalizedTransactionsPage>> Collect(IBankDataProvider provider, TransactionsRequest? first = null)
    {
        var result = new List<NormalizedTransactionsPage>();
        await foreach (var page in TransactionPaging.ReadAllAsync(provider, Context, "uid", first ?? new TransactionsRequest(), TestContext.Current.CancellationToken))
        {
            result.Add(page);
        }

        return result;
    }
}
