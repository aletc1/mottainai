using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Enums;
using static Mottainai.UnitTests.Application.Classification.RuleTestKit;

namespace Mottainai.UnitTests.Application.Classification;

public class RuleParserTests
{
    [Theory]
    [InlineData("contains", "\"mercadona\"", "COMPRA MERCADONA 0123", true)]
    [InlineData("contains", "\"mercadona\"", "COMPRA LIDL", false)]
    [InlineData("contains", "\"nómina\"", "Nomina marzo", true)]
    [InlineData("notContains", "\"lidl\"", "COMPRA LIDL", false)]
    [InlineData("notContains", "\"lidl\"", "COMPRA ALDI", true)]
    [InlineData("equals", "\"cafe central\"", "CAFÉ CENTRAL", true)]
    [InlineData("equals", "\"cafe\"", "CAFÉ CENTRAL", false)]
    [InlineData("startsWith", "\"compra\"", "Compra en tienda", true)]
    [InlineData("startsWith", "\"tienda\"", "Compra en tienda", false)]
    [InlineData("regex", "\"\\\\b(tgss|seguridad social)\\\\b\"", "PAGO SEGURIDAD SOCIAL", true)]
    [InlineData("regex", "\"\\\\bdia\\\\b\"", "SUPERMERCADOS DIA 22", true)]
    [InlineData("regex", "\"\\\\bdia\\\\b\"", "MEDIA MARKT", false)]
    public void Description_Conditions_IgnoreCaseAndAccents(string op, string value, string description, bool expected) =>
        Matches(One("description", op, value), Row(description: description)).ShouldBe(expected);

    [Fact]
    public void CounterpartyName_LooksOnlyAtTheCounterparty()
    {
        Matches(One("counterpartyName", "contains", "\"maria\""), Row(counterparty: "María García", description: "x")).ShouldBeTrue();
        Matches(One("counterpartyName", "contains", "\"maria\""), Row(counterparty: "Pedro", description: "maria")).ShouldBeFalse();
    }

    [Fact]
    public void Text_LooksAtEitherTheDescriptionOrTheCounterparty_AndNotContainsNeedsBothToBeFree()
    {
        Matches(One("text", "contains", "\"tgss\""), Row(description: "x", counterparty: "TGSS")).ShouldBeTrue();
        Matches(One("text", "contains", "\"tgss\""), Row(description: "TGSS", counterparty: "x")).ShouldBeTrue();
        Matches(One("text", "notContains", "\"tgss\""), Row(description: "x", counterparty: "TGSS")).ShouldBeFalse();
        Matches(One("text", "notContains", "\"tgss\""), Row(description: "x", counterparty: "y")).ShouldBeTrue();
    }

    [Fact]
    public void MissingText_MatchesNothingButNotContains()
    {
        var row = Row();

        Matches(One("description", "contains", "\"a\""), row).ShouldBeFalse();
        Matches(One("description", "notContains", "\"a\""), row).ShouldBeTrue();
    }

    [Fact]
    public void Iban_Equals_ComparesTheHash_AndNeverSeesTheIban()
    {
        var hash = Hash(7);
        var condition = One("counterpartyIban", "equals", HashJson(hash));

        Matches(condition, Row(iban: hash)).ShouldBeTrue();
        Matches(condition, Row(iban: Hash(8))).ShouldBeFalse();
        Matches(condition, Row(iban: null)).ShouldBeFalse();
    }

    [Fact]
    public void Iban_InClear_IsRefused_SoItIsNeverStored()
    {
        var errors = Errors(One("counterpartyIban", "equals", """{"iban":"ES9121000418450200051332"}"""));

        errors.ShouldBe([new RuleError("/conditions/all/0/value/iban", "iban-not-hashed")]);
    }

    [Theory]
    [InlineData("""{"hash":"AAAA"}""")]
    [InlineData("""{"hash":42}""")]
    [InlineData("""{"masked":"ES91 **** **** **** 1332"}""")]
    [InlineData("\"ES9121000418450200051332\"")]
    public void Iban_WithABadHash_IsInvalid(string value) =>
        Errors(One("counterpartyIban", "equals", value)).ShouldNotBeEmpty();

    [Fact]
    public void Iban_IsOwnAccount_MatchesTheHashOfAnyAccountOfTheFamily()
    {
        var context = new ClassificationContext { OwnAccountHashes = new HashSet<Web.Domain.ValueObjects.IbanHash> { Hash(1), Hash(2) } };
        var condition = One("counterpartyIban", "isOwnAccount");

        Matches(condition, Row(iban: Hash(2)), context).ShouldBeTrue();
        Matches(condition, Row(iban: Hash(3)), context).ShouldBeFalse();
        Matches(condition, Row(iban: null), context).ShouldBeFalse();
    }

    [Theory]
    [InlineData("eq", "-10", -10, true)]
    [InlineData("eq", "-10", -10.01, false)]
    [InlineData("gt", "-10", -9.99, true)]
    [InlineData("gt", "-10", -10, false)]
    [InlineData("gte", "-10", -10, true)]
    [InlineData("lt", "-10", -10.01, true)]
    [InlineData("lt", "-10", -10, false)]
    [InlineData("lte", "-10", -10, true)]
    [InlineData("between", """{"min":-100,"max":-50}""", -75, true)]
    [InlineData("between", """{"min":-100,"max":-50}""", -100, true)]
    [InlineData("between", """{"min":-100,"max":-50}""", -49.99, false)]
    [InlineData("between", """{"min":100}""", 1000, true)]
    [InlineData("between", """{"max":-5}""", -1000, true)]
    public void Amount_Conditions_AreSigned(string op, string value, double amount, bool expected) =>
        Matches(One("amount", op, value), Row(amount: (decimal)amount)).ShouldBe(expected);

    [Theory]
    [InlineData("gte", "100", -150, true)]
    [InlineData("gte", "100", 150, true)]
    [InlineData("gte", "100", -50, false)]
    [InlineData("between", """{"min":10,"max":20}""", -15, true)]
    [InlineData("eq", "15.5", 15.5, true)]
    public void AbsAmount_IgnoresTheSign(string op, string value, double amount, bool expected) =>
        Matches(One("absAmount", op, value), Row(amount: (decimal)amount)).ShouldBe(expected);

    [Theory]
    [InlineData("debit", -1, true)]
    [InlineData("debit", 1, false)]
    [InlineData("credit", 1, true)]
    [InlineData("credit", -1, false)]
    [InlineData("credit", 0, false)]
    [InlineData("debit", 0, false)]
    public void Sign_DistinguishesDebitsFromCredits(string sign, double amount, bool expected) =>
        Matches(One("sign", "is", $"\"{sign}\""), Row(amount: (decimal)amount)).ShouldBe(expected);

    [Fact]
    public void Currency_IsComparedIgnoringCase()
    {
        Matches(One("currency", "equals", "\"EUR\""), Row(currency: "EUR")).ShouldBeTrue();
        Matches(One("currency", "equals", "\"eur\""), Row(currency: "EUR")).ShouldBeTrue();
        Matches(One("currency", "equals", "\"EUR\""), Row(currency: "DKK")).ShouldBeFalse();
    }

    [Fact]
    public void Account_AndHolder_Conditions()
    {
        var other = Guid.NewGuid();
        var user = Guid.NewGuid();
        var context = new ClassificationContext { HoldersByAccount = new Dictionary<Guid, IReadOnlySet<Guid>> { [Account] = new HashSet<Guid> { user } } };

        Matches(One("account", "in", $"[\"{Account}\"]"), Row()).ShouldBeTrue();
        Matches(One("account", "in", $"[\"{other}\"]"), Row()).ShouldBeFalse();
        Matches(One("holder", "in", $"[\"{user}\",\"{other}\"]"), Row(), context).ShouldBeTrue();
        Matches(One("holder", "in", $"[\"{other}\"]"), Row(), context).ShouldBeFalse();
        Matches(One("holder", "in", $"[\"{user}\"]"), Row(account: Guid.NewGuid()), context).ShouldBeFalse();
    }

    [Theory]
    [InlineData("in", """["5411","5499"]""", "5499", true)]
    [InlineData("in", """["5411","5499"]""", "5812", false)]
    [InlineData("in", """["5411"]""", null, false)]
    [InlineData("between", """{"from":"5400","to":"5499"}""", "5411", true)]
    [InlineData("between", """{"from":"5400","to":"5499"}""", "5500", false)]
    [InlineData("between", """{"from":"5400","to":"5499"}""", null, false)]
    public void Mcc_Conditions(string op, string value, string? mcc, bool expected) =>
        Matches(One("mcc", op, value), Row(mcc: mcc)).ShouldBe(expected);

    [Fact]
    public void BankCodes_CompareNormalisedText()
    {
        Matches(One("bankTxCode", "equals", "\"Transferencia\""), Row(code: "TRANSFERENCIA")).ShouldBeTrue();
        Matches(One("bankTxCode", "contains", "\"transf\""), Row(code: "Transferencia")).ShouldBeTrue();
        Matches(One("bankTxSubCode", "equals", "\"sepa\""), Row(subCode: "SEPA")).ShouldBeTrue();
        Matches(One("bankTxSubCode", "equals", "\"sepa\""), Row(code: "SEPA")).ShouldBeFalse();
    }

    [Fact]
    public void MovementType_In_ChecksTheCurrentType()
    {
        Matches(One("movementType", "in", """["Expense","DebtPayment"]"""), Row(type: MovementType.Expense)).ShouldBeTrue();
        Matches(One("movementType", "in", """["Income"]"""), Row(type: MovementType.Expense)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(10, 20, 15, true)]
    [InlineData(10, 20, 10, true)]
    [InlineData(10, 20, 20, true)]
    [InlineData(10, 20, 21, false)]
    [InlineData(25, 5, 28, true)]
    [InlineData(25, 5, 2, true)]
    [InlineData(25, 5, 5, true)]
    [InlineData(25, 5, 6, false)]
    [InlineData(25, 5, 24, false)]
    [InlineData(25, 5, 25, true)]
    public void DayOfMonth_Between_WrapsAroundTheMonthEnd(int from, int to, int day, bool expected) =>
        Matches(One("dayOfMonth", "between", $$"""{"from":{{from}},"to":{{to}}}"""), Row(date: new DateOnly(2026, 3, day))).ShouldBe(expected);

    [Theory]
    [InlineData("""{"from":"2022-01-01","to":"2022-12-31"}""", "2022-06-15", true)]
    [InlineData("""{"from":"2022-01-01","to":"2022-12-31"}""", "2022-12-31", true)]
    [InlineData("""{"from":"2022-01-01","to":"2022-12-31"}""", "2023-01-01", false)]
    [InlineData("""{"from":"2022-01-01","to":null}""", "2030-01-01", true)]
    [InlineData("""{"from":null,"to":"2022-12-31"}""", "2010-01-01", true)]
    [InlineData("""{"from":null,"to":"2022-12-31"}""", "2023-01-01", false)]
    public void Date_Between_UsesTheBookingDate(string value, string date, bool expected) =>
        Matches(One("date", "between", value), Row(date: DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture))).ShouldBe(expected);

    [Fact]
    public void AllRequiresEveryCondition_AnyRequiresOne_AndGroupsNest()
    {
        var conditions = """
            {"all":[
              {"field":"sign","op":"is","value":"debit"},
              {"any":[
                {"field":"description","op":"contains","value":"tgss"},
                {"field":"counterpartyName","op":"contains","value":"seguridad social"}]}]}
            """;

        Matches(conditions, Row(description: "TGSS", amount: -5)).ShouldBeTrue();
        Matches(conditions, Row(counterparty: "Seguridad Social", amount: -5)).ShouldBeTrue();
        Matches(conditions, Row(description: "TGSS", amount: 5)).ShouldBeFalse();
        Matches(conditions, Row(description: "other", amount: -5)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("""{"all":[{"field":"nope","op":"contains","value":"x"}]}""", "/conditions/all/0/field", "unknown-field")]
    [InlineData("""{"all":[{"field":"description","op":"nope","value":"x"}]}""", "/conditions/all/0/op", "unknown-operator")]
    [InlineData("""{"all":[{"field":"description","op":"contains"}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"description","op":"contains","value":42}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"description","op":"contains","value":"  "}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"amount","op":"gt","value":"ten"}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"amount","op":"between","value":{}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"amount","op":"between","value":{"min":5,"max":1}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"amount","op":"between","value":{"min":1,"extra":1}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"sign","op":"is","value":"neutral"}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"mcc","op":"in","value":["54"]}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"dayOfMonth","op":"between","value":{"from":0,"to":5}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"dayOfMonth","op":"between","value":{"from":1,"to":32}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"date","op":"between","value":{"from":null,"to":null}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"date","op":"between","value":{"from":"01/02/2022"}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"date","op":"between","value":{"from":"2023-01-01","to":"2022-01-01"}}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"account","op":"in","value":["nope"]}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"movementType","op":"in","value":["Nope"]}]}""", "/conditions/all/0/value", "invalid-value")]
    [InlineData("""{"all":[{"field":"description","op":"contains","value":"x","extra":1}]}""", "/conditions/all/0/extra", "unknown-property")]
    [InlineData("""{"all":[]}""", "/conditions/all", "empty-group")]
    [InlineData("""{"all":[],"any":[]}""", "/conditions", "invalid-group")]
    [InlineData("""{"all":{}}""", "/conditions/all", "invalid-value")]
    [InlineData("""{"field":"description","op":"contains","value":"x"}""", "/conditions", "group-required")]
    [InlineData("""[]""", "/conditions", "invalid-value")]
    [InlineData("""{""", "/conditions", "invalid-json")]
    [InlineData("""{"all":[{"op":"contains","value":"x"}]}""", "/conditions/all/0", "field-required")]
    [InlineData("""{"all":[{"field":"description","value":"x"}]}""", "/conditions/all/0", "operator-required")]
    public void InvalidConditions_AreReportedWithTheirLocationAndACode(string json, string location, string code) =>
        Errors(json).ShouldContain(new RuleError(location, code));

    [Fact]
    public void Groups_CannotNestBeyondThreeLevels()
    {
        const string ok = """{"all":[{"any":[{"all":[{"field":"sign","op":"is","value":"debit"}]}]}]}""";
        const string tooDeep = """{"all":[{"any":[{"all":[{"any":[{"field":"sign","op":"is","value":"debit"}]}]}]}]}""";

        Errors(ok).ShouldBeEmpty();
        Errors(tooDeep).ShouldContain(e => e.Code == "too-deep");
    }

    [Fact]
    public void ARuleIsLimitedToFiftyConditions()
    {
        string Build(int n) => $$"""{"all":[{{string.Join(",", Enumerable.Repeat("""{"field":"sign","op":"is","value":"debit"}""", n))}}]}""";

        Errors(Build(50)).ShouldBeEmpty();
        Errors(Build(51)).ShouldContain(e => e.Code == "too-many-conditions");
    }

    [Fact]
    public void EveryErrorOfARuleIsReported_NotJustTheFirst() =>
        Errors("""{"all":[{"field":"x","op":"contains","value":"a"},{"field":"description","op":"y","value":"a"}]}""").Count.ShouldBe(2);

    [Fact]
    public void Errors_NeverCarryTheValueThatWasWrong() =>
        Errors(One("counterpartyIban", "equals", """{"iban":"ES9121000418450200051332"}""")).ShouldAllBe(e => !e.Location.Contains("ES91") && !e.Code.Contains("ES91"));

    [Theory]
    [InlineData("""{"setCategory":"AAAAAAAA-0000-0000-0000-000000000001"}""", true)]
    [InlineData("""{"addTags":["aaaaaaaa-0000-0000-0000-000000000001"]}""", true)]
    [InlineData("""{"setMovementType":"InternalTransfer"}""", true)]
    [InlineData("""{"setMovementType":"Unknown"}""", false)]
    [InlineData("""{"setMovementType":"Nope"}""", false)]
    [InlineData("""{"setCategory":"x"}""", false)]
    [InlineData("""{"addTags":[]}""", false)]
    [InlineData("""{"setCategoryPath":"A/B"}""", false)]
    [InlineData("""{}""", false)]
    [InlineData("""[]""", false)]
    public void Actions_AreValidated(string json, bool valid) => RuleParser.ParseActions(json).Errors.Count.ShouldBe(valid ? 0 : 1);

    [Fact]
    public void Actions_AreReadIntoTypedValues()
    {
        var category = Guid.NewGuid();
        var tag = Guid.NewGuid();
        var parsed = RuleParser.ParseActions($$"""{"setCategory":"{{category}}","addTags":["{{tag}}","{{tag}}"],"setMovementType":"Refund"}""");

        parsed.Actions!.CategoryId.ShouldBe(category);
        parsed.Actions.TagIds.ShouldBe([tag]);
        parsed.Actions.MovementType.ShouldBe(MovementType.Refund);
    }

    [Fact]
    public void Compile_ReturnsTheRule_OrTheErrorsOfBothDocuments()
    {
        var id = Guid.NewGuid();
        var good = RuleParser.Compile(id, 3, "Name", 10, One("sign", "is", "\"debit\""), $$"""{"setCategory":"{{Guid.NewGuid()}}"}""");
        var bad = RuleParser.Compile(id, 1, "Name", 10, """{"all":[]}""", "{}");

        good.Rule!.Version.ShouldBe(3);
        good.Rule.Priority.ShouldBe(10);
        bad.Rule.ShouldBeNull();
        bad.Errors.Count.ShouldBe(2);
    }
}
