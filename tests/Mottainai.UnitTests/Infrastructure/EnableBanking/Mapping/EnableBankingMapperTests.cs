using System.Text.Json;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Infrastructure.EnableBanking.Adapters;
using Mottainai.Web.Infrastructure.EnableBanking.Mapping;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Mapping;

public class EnableBankingMapperTests
{
    private static readonly TestHasherHolder Hasher = new();

    private static NormalizedTransaction Map(string itemJson)
    {
        using var document = JsonDocument.Parse(itemJson);
        EnableBankingMapper.TryMapTransaction(document.RootElement, Hasher.Value, out var transaction, out var reason).ShouldBeTrue(reason);

        return transaction!;
    }

    private static string? Skip(string itemJson)
    {
        using var document = JsonDocument.Parse(itemJson);
        EnableBankingMapper.TryMapTransaction(document.RootElement, Hasher.Value, out var transaction, out var reason).ShouldBeFalse();
        transaction.ShouldBeNull();

        return reason;
    }

    private static string Item(
        string indicator = "CRDT", string amount = "10.50", string currency = "EUR", string status = "BOOK", string extra = "",
        string dates = "\"booking_date\":\"2026-03-02\"") =>
        $$"""{"status":"{{status}}","credit_debit_indicator":"{{indicator}}","transaction_amount":{"currency":"{{currency}}","amount":"{{amount}}"},{{dates}}{{extra}}}""";

    [Fact]
    public void Amount_CreditIsPositive_DebitIsNegative()
    {
        Map(Item("CRDT", "4082.30")).Amount.Amount.ShouldBe(4082.30m);
        Map(Item("DBIT", "4082.30")).Amount.Amount.ShouldBe(-4082.30m);
        Map(Item("DBIT", "0.00")).Amount.Amount.ShouldBe(0m);
        Map(Item()).Amount.Currency.Code.ShouldBe("EUR");
    }

    [Fact]
    public void Amount_ReadsAJsonNumberToo()
    {
        var transaction = Map("""{"status":"BOOK","credit_debit_indicator":"DBIT","transaction_amount":{"currency":"EUR","amount":12.5},"booking_date":"2026-03-02"}""");

        transaction.Amount.Amount.ShouldBe(-12.5m);
    }

    [Theory]
    [InlineData("CRDT", "-5.00", "EUR")] // the API amount is positive; a negative one is not guessed
    [InlineData("CRDT", "1.234", "EUR")] // more than two decimals: numeric(18,2) would round it
    [InlineData("CRDT", "abc", "EUR")]
    [InlineData("XXX", "5.00", "EUR")]   // unknown indicator
    [InlineData("CRDT", "5.00", "eur")]
    [InlineData("CRDT", "5.00", "EU")]
    public void Amount_WhenItCannotBeTrusted_IsSkipped(string indicator, string amount, string currency) =>
        Skip(Item(indicator, amount, currency)).ShouldBe(SkipReasons.BadAmount);

    [Fact]
    public void Status_BookAndPending_AreMapped_TheRestAreSkipped()
    {
        Map(Item(status: "BOOK")).Status.ShouldBe(TransactionStatus.Booked);
        Map(Item(status: "PDNG")).Status.ShouldBe(TransactionStatus.Pending);
        Map(Item(status: "PDNG")).ProviderStatus.ShouldBe("PDNG");
        foreach (var status in new[] { "CNCL", "HOLD", "OTHR", "RJCT", "SCHD", "" })
        {
            Skip(Item(status: status)).ShouldBe(SkipReasons.UnsupportedStatus);
        }
    }

    [Fact]
    public void BookingDate_FallsBackToValueThenTransactionDate_AndSaysWhich()
    {
        var booking = Map(Item(dates: "\"booking_date\":\"2026-03-02\",\"value_date\":\"2026-03-03\",\"transaction_date\":\"2026-03-01\""));
        booking.BookingDate.ShouldBe(new DateOnly(2026, 3, 2));
        booking.BookingDateSource.ShouldBe(BookingDateSource.Booking);
        booking.ValueDate.ShouldBe(new DateOnly(2026, 3, 3));
        booking.TransactionDate.ShouldBe(new DateOnly(2026, 3, 1));

        var value = Map(Item(dates: "\"booking_date\":null,\"value_date\":\"2026-03-03\",\"transaction_date\":\"2026-03-01\""));
        value.BookingDate.ShouldBe(new DateOnly(2026, 3, 3));
        value.BookingDateSource.ShouldBe(BookingDateSource.Value);

        var transaction = Map(Item(dates: "\"transaction_date\":\"2026-03-01T10:15:00Z\""));
        transaction.BookingDate.ShouldBe(new DateOnly(2026, 3, 1));
        transaction.BookingDateSource.ShouldBe(BookingDateSource.Transaction);
    }

    [Fact]
    public void BookingDate_WithNoDateAtAll_IsSkipped() =>
        Skip(Item(dates: "\"booking_date\":null,\"value_date\":\"not a date\"")).ShouldBe(SkipReasons.NoDate);

    [Fact]
    public void Counterparty_OnADebitIsTheCreditor_OnACreditTheDebtor()
    {
        const string both = """
            ,"creditor":{"name":"Shop SL"},"creditor_account":{"iban":"ES9121000418450200051332"},
            "debtor":{"name":"Maria Lopez"},"debtor_account":{"iban":"DE89370400440532013000"}
            """;

        var debit = Map(Item("DBIT", extra: both));
        debit.CounterpartyName.ShouldBe("Shop SL");
        debit.CounterpartyIbanMasked!.Value.Value.ShouldBe("ES91 **** **** **** 1332");

        var credit = Map(Item("CRDT", extra: both));
        credit.CounterpartyName.ShouldBe("Maria Lopez");
        credit.CounterpartyIbanMasked!.Value.Value.ShouldBe("DE89 **** **** **** 3000");
    }

    [Fact]
    public void CounterpartyIban_IsMaskedAndHashed_NeverKeptInClear()
    {
        var transaction = Map(Item("DBIT", extra: ""","creditor_account":{"iban":"es91 2100 0418 4502 0005 1332"}"""));

        transaction.CounterpartyIbanHash.ShouldBe(Hasher.Value.Hash("ES9121000418450200051332"));
        transaction.CounterpartyIbanMasked!.Value.Value.ShouldNotContain("2100");
        transaction.CounterpartyIbanMasked.Value.Value.ShouldNotContain("0418");
        transaction.ToString().ShouldBe("NormalizedTransaction");
    }

    [Theory]
    [InlineData("""{"other":{"identification":"10658157881768","scheme_name":"BBAN"}}""")]
    [InlineData("""{"iban":null,"other":{"identification":"ES9121000418450200051332","scheme_name":"IBAN"}}""")]
    [InlineData("""{"iban":"not an iban"}""")]
    [InlineData("""{"iban":"12345"}""")]
    public void CounterpartyIban_WhenTheAccountHasNoWellFormedIban_IsAbsent(string account)
    {
        var transaction = Map(Item("DBIT", extra: $$""","creditor_account":{{account}}"""));

        transaction.CounterpartyIbanMasked.ShouldBeNull();
        transaction.CounterpartyIbanHash.ShouldBeNull();
    }

    [Fact]
    public void CounterpartyName_WithAnIbanInIt_IsMasked()
    {
        var transaction = Map(Item("DBIT", extra: """,  "creditor":{"name":"  Pago  ES9121000418450200051332\n"}"""));

        var name = transaction.CounterpartyName.ShouldNotBeNull();
        name.ShouldNotContain("2100");
        name.ShouldStartWith("Pago ES91");
    }

    [Fact]
    public void Description_JoinsTheLinesAndNormalisesWhitespace()
    {
        var transaction = Map(Item(extra: ",\"remittance_information\":[\"  Recibo   luz \",\"\\u00a0 contrato\\n123\",\"\"]"));

        transaction.Description.ShouldBe("Recibo luz contrato 123");
    }

    [Fact]
    public void Description_MasksAnIbanInTheFreeText()
    {
        var transaction = Map(Item(extra: ",\"remittance_information\":[\"Traspaso a ES9121000418450200051332 gracias\"]"));

        var description = transaction.Description.ShouldNotBeNull();
        description.ShouldNotContain("2100");
        description.ShouldNotContain("1332");
        description.ShouldStartWith("Traspaso a ES91");
    }

    [Theory]
    [InlineData(",\"remittance_information\":[]")]
    [InlineData(",\"remittance_information\":[\"  \"]")]
    [InlineData(",\"remittance_information\":null")]
    [InlineData("")]
    public void Description_WhenThereIsNone_IsNull(string extra) => Map(Item(extra: extra)).Description.ShouldBeNull();

    [Fact]
    public void Description_AStringInsteadOfAnArray_IsAccepted() =>
        Map(Item(extra: ",\"remittance_information\":\"one line\"")).Description.ShouldBe("one line");

    [Theory]
    [InlineData("5411", "5411")]
    [InlineData("0742", "0742")]
    [InlineData("541", null)]
    [InlineData("54110", null)]
    [InlineData("54a1", null)]
    [InlineData("", null)]
    public void Mcc_IsKeptOnlyWhenItIsFourDigits(string mcc, string? expected) =>
        Map(Item(extra: $",\"merchant_category_code\":\"{mcc}\"")).Mcc.ShouldBe(expected);

    [Fact]
    public void BankCodesAndReferences_AreCopied()
    {
        var transaction = Map(Item(extra: """
            ,"entry_reference":"E-1","transaction_id":"T-9",
            "bank_transaction_code":{"description":" Pago  con tarjeta ","code":"PMNT","sub_code":"CCRD"}
            """));

        transaction.EntryReference.ShouldBe("E-1");
        transaction.TransactionId.ShouldBe("T-9");
        transaction.BankTxCode.ShouldBe("PMNT");
        transaction.BankTxSubCode.ShouldBe("CCRD");
        transaction.BankTxDescription.ShouldBe("Pago con tarjeta");
    }

    [Fact]
    public void BankCodesAndReferences_WhenAbsentOrBlank_AreNull()
    {
        var transaction = Map(Item(extra: ",\"entry_reference\":\" \",\"transaction_id\":null,\"bank_transaction_code\":{\"code\":null,\"sub_code\":\"\"}"));

        transaction.EntryReference.ShouldBeNull();
        transaction.TransactionId.ShouldBeNull();
        transaction.BankTxCode.ShouldBeNull();
        transaction.BankTxSubCode.ShouldBeNull();
    }

    [Fact]
    public void RawJson_IsTheItemByteForByte()
    {
        // Odd spacing, an escaped character and an unknown field: nothing is normalised in the raw copy.
        const string item = "{ \"status\":\"BOOK\",  \"credit_debit_indicator\":\"CRDT\", \"transaction_amount\":{\"currency\":\"EUR\",\"amount\":\"1.00\"},\"booking_date\":\"2026-03-02\",\"note\":\"caf\\u00e9\", \"brand_new\":[1, 2] }";
        var page = $$"""{"transactions":[{{item}}],"continuation_key":null}""";
        using var document = JsonDocument.Parse(page);

        var mapped = EnableBankingMapper.MapTransactionsPage(document.RootElement, Hasher.Value, new DefaultAspspAdapter());

        mapped.Transactions.ShouldHaveSingleItem().RawJson.ShouldBe(item);
    }

    [Fact]
    public void Page_KeepsTheContinuationKey_EvenWhenEmpty()
    {
        var page = Page("""{"transactions":[],"continuation_key":"next-1"}""");

        page.Transactions.ShouldBeEmpty();
        page.ContinuationKey.ShouldBe("next-1");
    }

    [Theory]
    [InlineData("""{"transactions":[],"continuation_key":null}""")]
    [InlineData("""{"transactions":[]}""")]
    [InlineData("""{"transactions":[],"continuation_key":""}""")]
    public void Page_WithoutAKey_HasNone(string json) => Page(json).ContinuationKey.ShouldBeNull();

    [Fact]
    public void Page_OneOddItemIsListedAndTheRestIsKept()
    {
        var page = Page($$"""{"transactions":[{{Item()}},{{Item(status: "CNCL")}},42,{{Item("DBIT", "3.00")}}],"continuation_key":null}""");

        page.Transactions.Count.ShouldBe(2);
        page.Skipped.ShouldBe([new SkippedItem(1, SkipReasons.UnsupportedStatus), new SkippedItem(2, SkipReasons.MalformedItem)]);
    }

    [Theory]
    [InlineData("""{"continuation_key":null}""")]
    [InlineData("""{"transactions":null}""")]
    [InlineData("""{"transactions":{}}""")]
    public void Page_WithoutATransactionsArray_IsMalformed(string json)
    {
        using var document = JsonDocument.Parse(json);

        Should.Throw<FormatException>(() => EnableBankingMapper.MapTransactionsPage(document.RootElement, Hasher.Value, new DefaultAspspAdapter()));
    }

    [Fact]
    public void Page_AppliesTheAdapterToEveryMappedItem()
    {
        using var document = JsonDocument.Parse($$"""{"transactions":[{{Item()}},{{Item()}}]}""");

        var page = EnableBankingMapper.MapTransactionsPage(document.RootElement, Hasher.Value, new UppercasingAdapter());

        page.Transactions.ShouldAllBe(t => t.BankTxCode == "ADJUSTED");
    }

    [Fact]
    public void Account_ReadsTheDetailsAndMasksTheIban()
    {
        const string json = """
            {"account_id":{"iban":"ES9121000418450200051332","other":{"identification":"10658157881768","scheme_name":"BBAN"}},
             "all_account_ids":[{"identification":"1JST1HWY96QG3XL7N5","scheme_name":"IBAN"}],
             "name":"  Cuenta   nómina ","details":null,"usage":"PRIV","cash_account_type":"CACC","product":"Online","currency":"EUR",
             "uid":"uid-1","identification_hash":"HASH=="}
            """;
        using var document = JsonDocument.Parse(json);

        var account = EnableBankingMapper.MapAccount(document.RootElement, "fallback", Hasher.Value, new DefaultAspspAdapter());

        account.Uid.ShouldBe("uid-1");
        account.IdentificationHash.ShouldBe("HASH==");
        account.CashAccountType.ShouldBe("CACC");
        account.Currency.ShouldBe("EUR");
        account.Name.ShouldBe("Cuenta nómina");
        account.Product.ShouldBe("Online");
        account.Usage.ShouldBe("PRIV");
        account.IbanMasked!.Value.Value.ShouldBe("ES91 **** **** **** 1332");
        account.IbanHash.ShouldBe(Hasher.Value.Hash("ES9121000418450200051332"));
        account.RawJson.ShouldContain("ES9121000418450200051332"); // the raw copy is as received: it is sanitised before it is stored
    }

    [Fact]
    public void Account_WithoutAnIbanOrUid_UsesTheFallbackAndNoIban()
    {
        using var document = JsonDocument.Parse("""{"account_id":{"other":{"identification":"123","scheme_name":"BBAN"}},"cash_account_type":"CARD"}""");

        var account = EnableBankingMapper.MapAccount(document.RootElement, "fallback", Hasher.Value, new DefaultAspspAdapter());

        account.Uid.ShouldBe("fallback");
        account.IbanMasked.ShouldBeNull();
        account.IbanHash.ShouldBeNull();
        account.CashAccountType.ShouldBe("CARD");
    }

    [Fact]
    public void Balances_KeepTheBanksSignAndTypes()
    {
        using var document = JsonDocument.Parse("""
            {"balances":[
              {"name":"Booked","balance_amount":{"currency":"EUR","amount":"-120.40"},"balance_type":"CLBD","reference_date":"2026-03-02","last_change_date_time":"2026-03-02T08:00:00Z"},
              {"balance_amount":{"currency":"EUR","amount":"80.00"},"balance_type":"ITAV","reference_date":null}]}
            """);

        var balances = EnableBankingMapper.MapBalances(document.RootElement);

        balances.Count.ShouldBe(2);
        balances[0].Amount.Amount.ShouldBe(-120.40m);
        balances[0].BalanceType.ShouldBe("CLBD");
        balances[0].ReferenceDate.ShouldBe(new DateOnly(2026, 3, 2));
        balances[0].LastChangeDateTime.ShouldBe(new DateTimeOffset(2026, 3, 2, 8, 0, 0, TimeSpan.Zero));
        balances[1].ReferenceDate.ShouldBeNull();
    }

    [Theory]
    [InlineData("""{"balances":[{"balance_type":"CLBD"}]}""")]
    [InlineData("""{"balances":[{"balance_amount":{"currency":"EUR","amount":"1.234"},"balance_type":"CLBD"}]}""")]
    [InlineData("""{"balances":[{"balance_amount":{"currency":"EUR","amount":"1.00"}}]}""")]
    [InlineData("""{"nothing":[]}""")]
    public void Balances_ThatCannotBeRead_AreMalformed(string json)
    {
        using var document = JsonDocument.Parse(json);

        Should.Throw<FormatException>(() => EnableBankingMapper.MapBalances(document.RootElement));
    }

    private static NormalizedTransactionsPage Page(string json)
    {
        using var document = JsonDocument.Parse(json);

        return EnableBankingMapper.MapTransactionsPage(document.RootElement, Hasher.Value, new DefaultAspspAdapter());
    }

    private sealed class TestHasherHolder
    {
        public Web.Infrastructure.Security.HmacIbanHasher Value { get; } = TestHasher.Create();
    }

    private sealed class UppercasingAdapter : IAspspAdapter
    {
        public bool Matches(AspspRef aspsp) => true;

        public NormalizedTransaction Adjust(NormalizedTransaction transaction, JsonElement raw) => transaction with { BankTxCode = "ADJUSTED" };
    }
}
