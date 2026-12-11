using System.Globalization;
using System.Text.Json.Nodes;
using Mottainai.SpikeTools;

namespace Mottainai.UnitTests.SpikeTools;

public sealed class AnonymiserTests : IDisposable
{
    private readonly string _out = Path.Combine(Path.GetTempPath(), $"mottainai-fixtures-{Guid.NewGuid():N}");
    private readonly PrivateTerms _terms = PrivateTerms.ForTests("test-salt", SyntheticDump.HolderName);

    public void Dispose()
    {
        if (Directory.Exists(_out))
        {
            Directory.Delete(_out, recursive: true);
        }
    }

    [Fact]
    public void Write_RemovesEveryRealValue()
    {
        var dump = SyntheticDump.Create();

        Anonymise(dump);

        var text = string.Concat(Directory.GetFiles(_out, "*", SearchOption.AllDirectories).Select(File.ReadAllText));
        text.ShouldNotBeEmpty();
        foreach (var real in new[] { SyntheticDump.OwnIban, SyntheticDump.OtherOwnIban, SyntheticDump.ThirdPartyIban, SyntheticDump.CardNumber[..15], SyntheticDump.Phone,
                     "PEREZ", "LOPEZ", "SOLER", "CALLE FALSA", "SECRET TOWN", "11111111-2222", "abcdef0123456789", "sess-abc-123" })
        {
            text.ShouldNotContain(real);
        }
    }

    [Fact]
    public void Write_OutputPassesTheFixtureScannerEvenWithTheRealValuesAsForbidden()
    {
        var dump = SyntheticDump.Create();
        Anonymise(dump);

        var forbidden = new[] { SyntheticDump.OwnIban, SyntheticDump.OtherOwnIban, SyntheticDump.ThirdPartyIban, SyntheticDump.HolderName, SyntheticDump.FriendName };

        FixtureScanner.Scan(_out, forbidden).ShouldBeEmpty();
    }

    [Fact]
    public void Write_KeepsMerchantsCodesDatesAndSigns()
    {
        Anonymise(SyntheticDump.Create());

        var transactions = ReadTransactions();
        var card = transactions.First(t => (string?)t["merchant_category_code"] == "5411" && (string?)t["status"] == "BOOK");
        card["remittance_information"]!.AsArray()[0]!.GetValue<string>().ShouldContain("MERCADONA MADRID");
        card["credit_debit_indicator"]!.GetValue<string>().ShouldBe("DBIT");
        card["booking_date"]!.GetValue<string>().ShouldStartWith("2026-03-");
        card["bank_transaction_code"]!["code"]!.GetValue<string>().ShouldBe("CARD");
        transactions.ShouldContain(t => (string?)t["status"] == "PDNG");
    }

    [Fact]
    public void Write_PerturbsAmountsWithinFifteenPercentAndKeepsTwoDecimals()
    {
        Anonymise(SyntheticDump.Create());

        foreach (var transaction in ReadTransactions().Where(t => (string?)t["remittance_information"]!.AsArray()[0]!.GetValue<string>() is { } s && s.StartsWith("RECIBO", StringComparison.Ordinal)))
        {
            var text = transaction["transaction_amount"]!["amount"]!.GetValue<string>();
            var amount = decimal.Parse(text, CultureInfo.InvariantCulture);
            amount.ShouldBeInRange(61.90m * 0.85m - 0.01m, 61.90m * 1.15m + 0.01m);
            text.Split('.')[1].Length.ShouldBe(2);
        }
    }

    [Fact]
    public void Write_ReplacesFreeTextOfBizumAndTransfersButKeepsTheKeyword()
    {
        Anonymise(SyntheticDump.Create());

        var bizum = ReadTransactions().First(t => t["remittance_information"]!.AsArray()[0]!.GetValue<string>().StartsWith("BIZUM", StringComparison.Ordinal));
        bizum["remittance_information"]!.AsArray()[0]!.GetValue<string>().ShouldBe("BIZUM CONCEPTO DE PRUEBA");
        bizum["creditor"]!["name"]!.GetValue<string>().ShouldStartWith("PERSONA FICTICIA");
        bizum["creditor"]!.AsObject().ContainsKey("postal_address").ShouldBeFalse();
    }

    [Fact]
    public void Write_KeepsRecurringBusinessNamesButMasksRareAndPersonalOnes()
    {
        var dump = SyntheticDump.Create();
        var anonymiser = new Anonymiser(_terms, Analyser.OwnIbans([dump]));
        anonymiser.Write(dump, _out);

        var text = string.Concat(Directory.GetFiles(_out, "*", SearchOption.AllDirectories).Select(File.ReadAllText));
        text.ShouldContain("IBERDROLA CLIENTES SAU");
        text.ShouldContain("COMERCIO FICTICIO");
        text.ShouldNotContain("PANADERIA SECRETA");
        text.ShouldNotContain(SyntheticDump.LandlordName);
        anonymiser.MaskedNames.ShouldContain(SyntheticDump.LandlordName);
        anonymiser.MaskedNames.ShouldContain("PANADERIA SECRETA");
        anonymiser.MaskedNames.ShouldNotContain("IBERDROLA CLIENTES SAU");
    }

    [Fact]
    public void Write_PerturbsEveryAmountAndDropsBalancesItCannotRebuild()
    {
        Anonymise(SyntheticDump.Create());

        File.ReadAllText(Path.Combine(_out, "acc01", "details.json")).ShouldNotContain("2000.00");
        var pending = ReadTransactions().Single(t => (string?)t["status"] == "PDNG" && t["creditor"]?["name"] is not null);
        pending["balance_after_transaction"].ShouldBeNull();
        var amount = decimal.Parse(pending["transaction_amount"]!["amount"]!.GetValue<string>(), CultureInfo.InvariantCulture);
        amount.ShouldNotBe(700.00m);
    }

    [Fact]
    public void Write_TreatsAbbreviatedTransferWordingAsFreeText()
    {
        Anonymise(SyntheticDump.Create());

        var transfer = ReadTransactions().First(t => t["bank_transaction_code"]?["code"]?.GetValue<string>() == "TRF2");
        transfer["remittance_information"]!.AsArray()[0]!.GetValue<string>().ShouldBe("TRANSF. CONCEPTO DE PRUEBA");
        transfer["bank_transaction_code"]!["description"]!.GetValue<string>().ShouldNotContain("SOLER");
    }

    [Fact]
    public void Write_UsesTheSameFakeIbanEverywhere()
    {
        Anonymise(SyntheticDump.Create());

        var details = File.ReadAllText(Path.Combine(_out, "acc01", "details.json"));
        var session = File.ReadAllText(Path.Combine(_out, "session.json"));
        var fake = Iban.Pattern().Match(details).Value;

        Iban.IsValid(fake).ShouldBeTrue();
        Iban.IsFake(fake).ShouldBeTrue();
        session.ShouldContain(fake);
    }

    [Fact]
    public void Write_RecomputesTheRunningBalanceFromTheSample()
    {
        Anonymise(SyntheticDump.Create());

        var closing = decimal.Parse(
            JsonNode.Parse(File.ReadAllText(Path.Combine(_out, "acc01", "balances.json")))!["balances"]![0]!["balance_amount"]!["amount"]!.GetValue<string>(), CultureInfo.InvariantCulture);
        var withBalance = ReadTransactions().Where(t => t["balance_after_transaction"] is not null).ToList();

        withBalance.Count.ShouldBeGreaterThan(1);
        decimal.Parse(withBalance[0]["balance_after_transaction"]!["amount"]!.GetValue<string>(), CultureInfo.InvariantCulture).ShouldBe(closing);
        var second = decimal.Parse(withBalance[1]["balance_after_transaction"]!["amount"]!.GetValue<string>(), CultureInfo.InvariantCulture);
        var firstAmount = decimal.Parse(withBalance[0]["transaction_amount"]!["amount"]!.GetValue<string>(), CultureInfo.InvariantCulture);
        second.ShouldBe(closing + firstAmount);
    }

    [Fact]
    public void Write_SplitsTheSampleIntoPagesChainedByContinuationKey()
    {
        Anonymise(SyntheticDump.Create());

        var pages = Directory.GetFiles(Path.Combine(_out, "acc01"), "transactions-page-*.json").Order(StringComparer.Ordinal).ToList();
        pages.Count.ShouldBeGreaterThan(1);
        JsonNode.Parse(File.ReadAllText(pages[0]))!["continuation_key"]!.GetValue<string>().ShouldBe("fixture-page-2");
        JsonNode.Parse(File.ReadAllText(pages[^1]))!["continuation_key"].ShouldBeNull();
    }

    [Fact]
    public void Write_IsDeterministicForTheSameSalt()
    {
        var other = Path.Combine(Path.GetTempPath(), $"mottainai-fixtures-{Guid.NewGuid():N}");
        try
        {
            Anonymise(SyntheticDump.Create());
            new Anonymiser(_terms, Analyser.OwnIbans([SyntheticDump.Create()])).Write(SyntheticDump.Create(), other);

            File.ReadAllText(Path.Combine(other, "session.json")).ShouldBe(File.ReadAllText(Path.Combine(_out, "session.json")));
        }
        finally
        {
            Directory.Delete(other, recursive: true);
        }
    }

    private void Anonymise(SessionDump dump) => new Anonymiser(_terms, Analyser.OwnIbans([dump])).Write(dump, _out);

    private List<JsonNode> ReadTransactions() =>
        Directory.GetFiles(Path.Combine(_out, "acc01"), "transactions-page-*.json").Order(StringComparer.Ordinal)
            .SelectMany(f => JsonNode.Parse(File.ReadAllText(f))!["transactions"]!.AsArray().OfType<JsonNode>().Select(t => t.DeepClone()))
            .ToList();
}
