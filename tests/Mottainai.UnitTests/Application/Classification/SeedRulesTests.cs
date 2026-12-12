using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Classification;
using Mottainai.Web.Domain.Enums;
using static Mottainai.UnitTests.Application.Classification.RuleTestKit;

namespace Mottainai.UnitTests.Application.Classification;

public class SeedRulesTests
{
    private static readonly Dictionary<string, Guid> Categories = CategoryTemplate.Keys.ToDictionary(k => k, _ => Guid.NewGuid());

    [Fact]
    public void EverySeedRule_IsValid_PointsAtACategoryOfTheTemplate_AndHasAUniqueKeyAndPriority()
    {
        SeedRules.All.Count.ShouldBeGreaterThan(10);
        SeedRules.All.Select(s => s.Key).Distinct().Count().ShouldBe(SeedRules.All.Count);
        SeedRules.All.Select(s => s.Priority).Distinct().Count().ShouldBe(SeedRules.All.Count);
        SeedRules.All.ShouldAllBe(s => s.Priority >= 1000);
        SeedRules.All.ShouldAllBe(s => Categories.ContainsKey(s.CategoryKey));

        foreach (var seed in SeedRules.All)
        {
            RuleParser.ParseConditions(seed.Conditions.GetRawText()).Errors.ShouldBeEmpty(seed.Key);
        }
    }

    [Fact]
    public void Installing_BuildsEveryRuleWithTheFamilysCategoryIds_AndTheirFirstVersion()
    {
        var tenant = Guid.NewGuid();
        var (rules, versions) = SeedRuleInstaller.Build(tenant, DateTimeOffset.UtcNow, Categories, new HashSet<string>());

        rules.Count.ShouldBe(SeedRules.All.Count);
        versions.Count.ShouldBe(rules.Count);
        rules.ShouldAllBe(r => r.TenantId == tenant && r.IsSystem && r.IsActive && r.Version == 1 && r.SeedKey != null);
        foreach (var rule in rules)
        {
            var (compiled, errors) = RuleParser.Compile(rule.Id, rule.Version, rule.Name, rule.Priority, rule.Conditions, rule.Actions);
            errors.ShouldBeEmpty(rule.SeedKey);
            Categories.Values.ShouldContain(compiled!.Actions.CategoryId!.Value);
        }

        versions.Select(v => v.RuleId).ShouldBe(rules.Select(r => r.Id));
    }

    [Fact]
    public void Installing_IsIdempotent_NeverReAddsARuleTheFamilyHasEditedOrDisabled_AndSkipsMissingCategories()
    {
        var existing = SeedRules.All.Take(3).Select(s => s.Key).ToHashSet();
        var (rest, _) = SeedRuleInstaller.Build(Guid.NewGuid(), DateTimeOffset.UtcNow, Categories, existing);
        var (none, _) = SeedRuleInstaller.Build(Guid.NewGuid(), DateTimeOffset.UtcNow, Categories, SeedRules.All.Select(s => s.Key).ToHashSet());
        var without = Categories.Where(c => c.Key != "groceries.supermarket").ToDictionary();
        var (skipped, _) = SeedRuleInstaller.Build(Guid.NewGuid(), DateTimeOffset.UtcNow, without, new HashSet<string>());

        rest.Count.ShouldBe(SeedRules.All.Count - 3);
        none.ShouldBeEmpty();
        skipped.Select(r => r.SeedKey).ShouldNotContain("seed.supermarkets");
    }

    [Theory]
    [InlineData("COMPRA MERCADONA VALENCIA 0231", -45.2, "groceries.supermarket")]
    [InlineData("Compra en Carrefour Express", -12, "groceries.supermarket")]
    [InlineData("SUPERMERCADOS DIA 22", -8, "groceries.supermarket")]
    [InlineData("IBERDROLA CLIENTES SAU RECIBO", -60, "utilities.electricity")]
    [InlineData("NEDGIA RECIBO GAS", -20, "utilities.gas")]
    [InlineData("CANAL DE ISABEL II RECIBO", -30, "utilities.water")]
    [InlineData("MOVISTAR FUSION RECIBO", -70, "utilities.internet")]
    [InlineData("DIGI SPAIN TELECOM", -10, "utilities.mobile")]
    [InlineData("MAPFRE FAMILIAR RECIBO", -50, "insurance.other_insurance")]
    [InlineData("SANITAS SEGUROS", -80, "insurance.health_insurance")]
    [InlineData("AGENCIA TRIBUTARIA AEAT 100", -300, "taxes.irpf")]
    [InlineData("AYUNTAMIENTO DE MADRID TASA BASURAS", -90, "taxes.municipal")]
    [InlineData("AYUNTAMIENTO DE MADRID IBI 2026", -400, "taxes.ibi")]
    [InlineData("IVTM 2026 AYTO", -100, "taxes.ivtm")]
    [InlineData("DGT TASA TRAFICO", -20, "taxes.other_taxes")]
    [InlineData("TGSS COTIZACION EMPLEADOS DE HOGAR", -250, "taxes.other_taxes")]
    [InlineData("TRANSFERENCIA NOMINA EMPRESA SL", 2500, "income.salary")]
    [InlineData("LIQUIDACION TARJETA CREDITO", -300, "internal_transfer")]
    public void TheSeedRules_ClassifyTypicalSpanishMovements(string description, double amount, string expectedKey)
    {
        var (rules, _) = SeedRuleInstaller.Build(Guid.NewGuid(), DateTimeOffset.UtcNow, Categories, new HashSet<string>());
        var compiled = rules.Select(r => RuleParser.Compile(r.Id, r.Version, r.Name, r.Priority, r.Conditions, r.Actions).Rule!).OrderBy(r => r.Priority).ToList();
        var context = new ClassificationContext { ActiveCategories = Categories.Values.ToHashSet() };
        var state = new ClassificationState(null, MovementType.Expense, null, null, false, []);

        var result = ClassificationEngine.Evaluate(Row(amount: (decimal)amount, description: description), state, compiled, context);

        result.CategoryId.ShouldBe(Categories[expectedKey], description);
    }

    [Theory]
    [InlineData("MEDIA MARKT TV", -400)]
    [InlineData("MEDIAMARKT", -100)]
    [InlineData("Cafe Central", -3)]
    [InlineData("Bizum de Ana", 20)]
    [InlineData("REGALO NOMINAL", -50)]
    [InlineData("COBRO NOMINA", -10)]
    public void TheSeedRules_LeaveOtherMovementsAlone(string description, double amount)
    {
        var (rules, _) = SeedRuleInstaller.Build(Guid.NewGuid(), DateTimeOffset.UtcNow, Categories, new HashSet<string>());
        var compiled = rules.Select(r => RuleParser.Compile(r.Id, r.Version, r.Name, r.Priority, r.Conditions, r.Actions).Rule!).ToList();
        var context = new ClassificationContext { ActiveCategories = Categories.Values.ToHashSet() };
        var state = new ClassificationState(null, MovementType.Expense, null, null, false, []);

        ClassificationEngine.Evaluate(Row(amount: (decimal)amount, description: description), state, compiled, context).CategoryId.ShouldBeNull(description);
    }

    [Fact]
    public void TheOwnAccountRule_MarksATransferBetweenTheFamilysAccountsAsAnInternalTransfer()
    {
        var own = Hash(9);
        var (rules, _) = SeedRuleInstaller.Build(Guid.NewGuid(), DateTimeOffset.UtcNow, Categories, new HashSet<string>());
        var compiled = rules.Select(r => RuleParser.Compile(r.Id, r.Version, r.Name, r.Priority, r.Conditions, r.Actions).Rule!).OrderBy(r => r.Priority).ToList();
        var context = new ClassificationContext { ActiveCategories = Categories.Values.ToHashSet(), CategoryKinds = Categories.ToDictionary(c => c.Value, c => c.Key == "internal_transfer" ? CategoryKind.Transfer : CategoryKind.Expense), OwnAccountHashes = new HashSet<Web.Domain.ValueObjects.IbanHash> { own } };
        var state = new ClassificationState(null, MovementType.Expense, null, null, false, []);

        var result = ClassificationEngine.Evaluate(Row(amount: -500, description: "TRASPASO", iban: own), state, compiled, context);

        (result.CategoryId, result.MovementType).ShouldBe((Categories["internal_transfer"], MovementType.InternalTransfer));
    }
}
