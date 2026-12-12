using System.Globalization;
using System.Text;
using System.Text.Json;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Infrastructure.EnableBanking.Adapters;
using Mottainai.Web.Infrastructure.EnableBanking.Mapping;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Mapping;

/// <summary>The anonymised responses of the sandbox's Mock ASPSP (the only bank captured so far), through the real mappers.</summary>
public class MockAspspFixtureMappingTests
{
    private const string Bank = "mock-aspsp";
    private static readonly Web.Infrastructure.Security.HmacIbanHasher Hasher = TestHasher.Create();
    private static readonly MockAspspAdapter Adapter = new();

    [Fact]
    public void Transactions_AllPagesMap_WithNoSkippedItem()
    {
        var pages = MapPages();

        pages.Count.ShouldBe(6);
        pages.Sum(p => p.Transactions.Count).ShouldBe(55);
        pages.SelectMany(p => p.Skipped).ShouldBeEmpty();
        pages[..^1].ShouldAllBe(p => !string.IsNullOrEmpty(p.ContinuationKey));
        pages[^1].ContinuationKey.ShouldBeNull();
    }

    [Fact]
    public void Transactions_KeepTheirRawJsonExactlyAsCaptured()
    {
        foreach (var file in FixturePaths.TransactionPages(Bank, "acc01"))
        {
            var text = File.ReadAllText(file);
            using var document = JsonDocument.Parse(text);
            var page = EnableBankingMapper.MapTransactionsPage(document.RootElement, Hasher, Adapter);

            var original = document.RootElement.GetProperty("transactions").EnumerateArray().Select(e => e.GetRawText()).ToList();
            page.Transactions.Select(t => t.RawJson).ShouldBe(original);
            original.ShouldAllBe(raw => text.Contains(raw, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Transactions_SignAndStatusFollowTheBank()
    {
        var transactions = MapPages().SelectMany(p => p.Transactions).ToList();

        transactions.ShouldAllBe(t => t.Status == TransactionStatus.Booked && t.ProviderStatus == "BOOK");
        transactions.ShouldAllBe(t => t.Amount.Currency.Code == "DKK");
        transactions.ShouldAllBe(t => t.BookingDateSource == BookingDateSource.Booking);
        transactions.Count(t => t.Amount.Amount > 0).ShouldBe(RawIndicators().Count(i => i == "CRDT"));
        transactions.Count(t => t.Amount.Amount < 0).ShouldBe(RawIndicators().Count(i => i == "DBIT"));
    }

    [Fact]
    public void Transactions_MatchTheirSnapshot() =>
        Snapshot.Assert("mock-aspsp-transactions", string.Join('\n', MapPages().SelectMany(p => p.Transactions).Select(Describe)));

    [Fact]
    public void Session_IsMapped()
    {
        using var document = JsonDocument.Parse(FixturePaths.Read(Bank, "session.json"));

        var session = EnableBankingSessionMapper.MapSession(document.RootElement, Encoding.UTF8.GetString(FixturePaths.Read(Bank, "session.json")));

        session.SessionId.ShouldBe("94bd4d63-b0f7-bf3e-d008-cbaad836c423");
        session.Aspsp.ShouldBe(new AspspRef("Mock ASPSP", "ES"));
        session.PsuType.ShouldBe("personal");
        session.ValidUntil.ShouldNotBeNull();
        var account = session.Accounts.ShouldHaveSingleItem();
        account.Uid.ShouldBe("abaeef0b-0dfd-9dab-a8db-677b70d4da4b");
        account.CashAccountType.ShouldBe("CACC");
        account.Currency.ShouldBe("DKK");
        account.IdentificationHash.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public void Details_AreMapped_AndTheIbanIsMaskedAndHashed()
    {
        using var document = JsonDocument.Parse(FixturePaths.Read(Bank, "acc01", "details.json"));

        var account = EnableBankingMapper.MapAccount(document.RootElement, "fallback", Hasher, Adapter);

        account.Uid.ShouldBe("abaeef0b-0dfd-9dab-a8db-677b70d4da4b");
        account.CashAccountType.ShouldBe("CACC");
        account.Currency.ShouldBe("DKK");
        account.Name.ShouldBe("CUENTA DE PRUEBA");
        account.Usage.ShouldBe("PRIV");
        account.IbanMasked!.Value.Value.ShouldBe("DK77 **** **** **** 0001");
        account.IbanHash.ShouldBe(Hasher.Hash("DK7799990000000001"));
    }

    [Fact]
    public void Balances_AreMapped()
    {
        using var document = JsonDocument.Parse(FixturePaths.Read(Bank, "acc01", "balances.json"));

        var balances = EnableBankingMapper.MapBalances(document.RootElement);

        balances.Select(b => b.BalanceType).ShouldBe(["ITBD", "OTHR", "ITAV"]);
        balances.ShouldAllBe(b => b.Amount.Amount == 12452.09m && b.Amount.Currency.Code == "DKK" && b.ReferenceDate == new DateOnly(2021, 9, 14));
    }

    [Fact]
    public void TheMockAdapter_SaysLongestIsNotReliable()
    {
        Adapter.Matches(new AspspRef("Mock ASPSP", "ES")).ShouldBeTrue();
        Adapter.Traits.LongestStrategyIsReliable.ShouldBeFalse();
    }

    private static List<NormalizedTransactionsPage> MapPages() => FixturePaths.TransactionPages(Bank, "acc01").Select(file =>
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(file));

        return EnableBankingMapper.MapTransactionsPage(document.RootElement, Hasher, Adapter);
    }).ToList();

    private static List<string?> RawIndicators() => FixturePaths.TransactionPages(Bank, "acc01").SelectMany(file =>
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(file));

        return document.RootElement.GetProperty("transactions").EnumerateArray().Select(t => t.GetProperty("credit_debit_indicator").GetString()).ToList();
    }).ToList();

    // Everything the mapper decided, one line per transaction; the raw JSON is covered by its own test. The hash is shortened: it is only there to show who matches whom.
    private static string Describe(NormalizedTransaction t) => string.Join(" | ",
    [
        t.Status,
        t.Amount.Amount.ToString("0.00", CultureInfo.InvariantCulture) + " " + t.Amount.Currency,
        $"{t.BookingDate:yyyy-MM-dd} ({t.BookingDateSource})",
        $"value={t.ValueDate:yyyy-MM-dd}",
        $"txdate={t.TransactionDate:yyyy-MM-dd}",
        $"party={t.CounterpartyName}",
        $"iban={t.CounterpartyIbanMasked?.Value}",
        $"hash={(t.CounterpartyIbanHash is { } h ? Convert.ToHexString(h.AsSpan())[..12] : null)}",
        $"desc={t.Description}",
        $"mcc={t.Mcc}",
        $"code={t.BankTxCode}/{t.BankTxSubCode}/{t.BankTxDescription}",
        $"entry={t.EntryReference}",
        $"id={t.TransactionId}",
    ]);
}
