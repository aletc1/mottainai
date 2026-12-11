using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

/// <summary>The models must read what Enable Banking really returned; these are anonymised sandbox responses.</summary>
public class EnableBankingFixtureTests
{
    private static readonly string Folder = FindFixtureFolder();

    [Fact]
    public void Session_IsReadByTheModels()
    {
        var session = EnableBankingJson.Deserialize<SessionResponse>(File.ReadAllBytes(Path.Combine(Folder, "session.json")));

        session.SessionId.ShouldNotBeNullOrEmpty();
        var account = session.Accounts.ShouldHaveSingleItem();
        account.Uid.ShouldNotBeNullOrEmpty();
        account.CashAccountType.ShouldBe("CACC");
    }

    [Fact]
    public void TransactionPages_AreReadByTheModelsAndChainedByContinuationKey()
    {
        var pages = Directory.GetFiles(Path.Combine(Folder, "acc01"), "transactions-page-*.json").Order(StringComparer.Ordinal)
            .Select(f => EnableBankingJson.Deserialize<TransactionsResponse>(File.ReadAllBytes(f))).ToList();

        pages.Count.ShouldBeGreaterThan(1);
        pages[..^1].ShouldAllBe(p => !string.IsNullOrEmpty(p.ContinuationKey));
        pages[^1].ContinuationKey.ShouldBeNull();

        var transactions = pages.SelectMany(p => p.Transactions).ToList();
        transactions.ShouldAllBe(t => t.TransactionAmount.Amount >= 0 && t.TransactionAmount.Currency.Length == 3);
        transactions.ShouldAllBe(t => t.CreditDebitIndicator == "CRDT" || t.CreditDebitIndicator == "DBIT");
        transactions.ShouldContain(t => t.MerchantCategoryCode != null);
        transactions.ShouldContain(t => t.BankTransactionCode != null);
    }

    private static string FindFixtureFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "tests", "fixtures", "enablebanking", "mock-aspsp");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("tests/fixtures/enablebanking/mock-aspsp not found above the test binaries.");
    }
}
