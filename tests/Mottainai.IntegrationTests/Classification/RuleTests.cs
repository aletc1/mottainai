using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>Rules as the family manages them: versions, the IBAN hash, enabling, "create from this movement", and the precedence on real rows.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class RuleTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private const string Iban = "ES7921000813610123456789";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARuleWithNoConditionsOrNoActions_IsAnInvalidRule_NotAFailure()
    {
        var result = await H.AskAsync(m => m.Send(new SaveRule(null, "x", 1, true, default, default, Ui), Ct));
        var preview = await H.AskAsync(m => m.Send(new PreviewRule(null, "x", 1, true, default, default, Ui), Ct));

        result.IsSuccess.ShouldBeFalse();
        result.Code.ShouldBe("invalid-rule");
        preview.Value!.Errors.ShouldNotBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EverySave_IsANewVersion_AndTheOldOnesStayReadable()
    {
        var housing = await CategoryIdAsync("housing");
        var rule = await SaveRuleAsync("First", Contains("alpha"), $$"""{"setCategory":"{{housing}}"}""");

        var edited = await SaveRuleAsync("Second", Contains("beta"), $$"""{"setCategory":"{{housing}}"}""", priority: 20, id: rule.Id);
        var disabled = (await H.AskAsync(m => m.Send(new SetRuleEnabled(rule.Id, false, Ui), Ct))).Value!;
        var detail = (await H.AskAsync(m => m.Send(new GetRule(rule.Id), Ct))).Value!;

        (rule.Version, edited.Version, disabled.Version).ShouldBe((1, 2, 3));
        detail.Versions.Select(v => (v.Version, v.Name, v.Enabled)).ShouldBe([(3, "Second", false), (2, "Second", true), (1, "First", true)]);
        detail.Rule.Priority.ShouldBe(20);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EnablingARuleThatIsAlreadyEnabled_ChangesNothing()
    {
        var rule = await SaveRuleAsync("R", Contains("alpha"), $$"""{"setCategory":"{{await CategoryIdAsync("housing")}}"}""");
        var before = await FingerprintAsync();

        var result = await H.AskAsync(m => m.Send(new SetRuleEnabled(rule.Id, true, Ui), Ct));

        result.Value!.Version.ShouldBe(1);
        (await FingerprintAsync()).ShouldBe(before);
    }

    [Theory]
    [InlineData("", 100)]
    [InlineData("   ", 100)]
    [InlineData("ok", -1)]
    [InlineData("ok", 2_000_000)]
    [Trait("Category", "Integration")]
    public async Task ARuleWithABadNameOrPriority_IsRefused(string name, int priority)
    {
        var housing = await CategoryIdAsync("housing");

        var result = await H.AskAsync(m => m.Send(new SaveRule(null, name, priority, true, J(Contains("a")), J($$"""{"setCategory":"{{housing}}"}"""), Ui), Ct));

        result.Code.ShouldBe("invalid-rule");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARuleThatDoesNotParse_OrPointsAtAMissingOrArchivedNode_IsRefused()
    {
        var node = await NodeAsync(TreeKind.Category, "Gone");
        await H.AskAsync(m => m.Send(new Web.Application.Commands.Trees.ArchiveNode(TreeKind.Category, node, true, Ui), Ct));

        var badCondition = await H.AskAsync(m => m.Send(new SaveRule(null, "x", 1, true, J("""{"all":[]}"""), J($$"""{"setCategory":"{{node}}"}"""), Ui), Ct));
        var archived = await H.AskAsync(m => m.Send(new SaveRule(null, "x", 1, true, J(Contains("a")), J($$"""{"setCategory":"{{node}}"}"""), Ui), Ct));
        var missing = await H.AskAsync(m => m.Send(new SaveRule(null, "x", 1, true, J(Contains("a")), J($$"""{"setCategory":"{{Guid.NewGuid()}}"}"""), Ui), Ct));
        var noActions = await H.AskAsync(m => m.Send(new SaveRule(null, "x", 1, true, J(Contains("a")), J("{}"), Ui), Ct));
        var housing = await CategoryIdAsync("housing");
        var absent = await H.AskAsync(m => m.Send(new SaveRule(Guid.NewGuid(), "x", 1, true, J(Contains("a")), J($$"""{"setCategory":"{{housing}}"}"""), Ui), Ct));

        new[] { badCondition, archived, missing, noActions }.ShouldAllBe(r => r.Code == "invalid-rule");
        absent.Code.ShouldBe("rule-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APathInARule_BecomesTheIdOfTheNode_AndTagPathsBecomeTagIds()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var social = await NodeAsync(TreeKind.Tag, "Taxes/Social security");

        var rule = await SaveRuleAsync("Paths", Contains("a"), """{"setCategoryPath":"housekeeping/salary","addTagPaths":["Taxes/Social security"]}""");

        rule.Actions.GetProperty("setCategory").GetGuid().ShouldBe(salary);
        rule.Actions.GetProperty("addTags").EnumerateArray().Select(t => t.GetGuid()).ShouldBe([social]);
        rule.Actions.TryGetProperty("setCategoryPath", out _).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnIbanTypedInARule_IsStoredOnlyAsItsHashAndItsMaskedForm_NeverInTheDatabaseOrTheAudit()
    {
        var housing = await CategoryIdAsync("housing");
        var rule = await SaveRuleAsync("By IBAN", $$$"""{"all":[{"field":"counterpartyIban","op":"equals","value":{"iban":"{{{Iban}}}"}}]}""", $$"""{"setCategory":"{{housing}}"}""");

        var everything = await H.QueryAsync(async db =>
        {
            var rules = await db.ClassificationRules.AsNoTracking().Select(r => r.Conditions + r.Actions).ToListAsync(Ct);
            var versions = await db.ClassificationRuleVersions.AsNoTracking().Select(v => v.Conditions).ToListAsync(Ct);
            var audit = await db.AuditLog.AsNoTracking().Select(a => a.Details).ToListAsync(Ct);

            return string.Join("|", rules.Concat(versions).Concat(audit.Where(a => a != null).Cast<string>()));
        });

        everything.ShouldNotContain(Iban);
        everything.ShouldNotContain("79210008");
        var value = rule.Conditions.GetProperty("all")[0].GetProperty("value");
        value.GetProperty("masked").GetString().ShouldBe("ES79 **** **** **** 6789");
        Convert.FromBase64String(value.GetProperty("hash").GetString()!).ShouldBe(H.Hasher.Hash(Iban).ToArray());
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnIbanRule_ClassifiesTheMovementsWhoseCounterpartyHashMatches()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var rule = await SaveRuleAsync("By IBAN", $$$"""{"all":[{"field":"counterpartyIban","op":"equals","value":{"iban":"{{{Iban}}}"}}]}""", $$"""{"setCategory":"{{salary}}"}""");
        var hit = await H.AddTransactionAsync("Transferencia", -900m, iban: H.Hasher.Hash(Iban));
        var miss = await H.AddTransactionAsync("Transferencia", -900m, iban: H.Hasher.Hash("ES9121000418450200051332"));
        var none = await H.AddTransactionAsync("Transferencia", -900m);

        await ApplyAsync((await ProposeAsync(rule.Id)).Id);

        (await H.TransactionAsync(hit)).CategoryId.ShouldBe(salary);
        (await H.TransactionAsync(miss)).CategoryId.ShouldBeNull();
        (await H.TransactionAsync(none)).CategoryId.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInvalidIbanInARule_IsAnError_NotAHash()
    {
        var housing = await CategoryIdAsync("housing");

        var preview = (await H.AskAsync(m => m.Send(new PreviewRule(null, "x", 1, true, J("""{"all":[{"field":"counterpartyIban","op":"equals","value":{"iban":"not an iban"}}]}"""), J($$"""{"setCategory":"{{housing}}"}"""), Ui), Ct))).Value!;

        preview.Errors.ShouldContain(e => e.Location == "/conditions/all/0/value/iban" && e.Code == "invalid-iban");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreatingARuleFromAMovement_PrefillsTheCounterpartyIbanAndSign_AndItCanBeSaved()
    {
        var iban = H.Hasher.Hash(Iban);
        var id = await H.AddTransactionAsync("Transferencia mensual", -900m, counterparty: "MARIA GARCIA", iban: iban);
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");

        var draft = (await H.AskAsync(m => m.Send(new DraftRuleFromTransaction(id), Ct))).Value!;
        var rule = await SaveRuleAsync(draft.Name, draft.Conditions.GetRawText(), $$"""{"setCategory":"{{salary}}"}""", draft.Priority);
        await ApplyAsync((await ProposeAsync(rule.Id)).Id);

        draft.Name.ShouldBe("MARIA GARCIA");
        draft.Conditions.GetRawText().ShouldContain("fromTransaction");
        draft.Conditions.GetRawText().ShouldContain("\"sign\"");
        rule.Conditions.GetRawText().ShouldNotContain("fromTransaction"); // stored as the hash
        (await H.TransactionAsync(id)).CategoryId.ShouldBe(salary);
        (await H.AskAsync(m => m.Send(new DraftRuleFromTransaction(Guid.NewGuid()), Ct))).Code.ShouldBe("transaction-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task DisablingARule_DoesNotTouchWhatItClassified_UntilItIsAppliedAgain()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var rule = await SaveRuleAsync("Maria", Contains("maria"), $$"""{"setCategory":"{{salary}}"}""");
        var id = await H.AddTransactionAsync("pago maria", -900m);
        await ApplyAsync((await ProposeAsync(rule.Id)).Id);

        await H.AskAsync(m => m.Send(new SetRuleEnabled(rule.Id, false, Ui), Ct));
        (await H.TransactionAsync(id)).CategoryId.ShouldBe(salary);

        var revert = await ApplyAsync((await ProposeAsync(rule.Id)).Id);

        revert.ItemCount.ShouldBe(1);
        var row = await H.TransactionAsync(id);
        (row.CategoryId, row.ClassificationSource, row.RuleId).ShouldBe((null, null, null));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EditingARule_AndApplyingItAgain_MovesTheMovementsItNoLongerMatchesToTheNextBestThing()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var maria = await SaveRuleAsync("Maria", Contains("maria"), $$"""{"setCategory":"{{salary}}"}""", priority: 10);
        var mercadonaMaria = await H.AddTransactionAsync("Mercadona maria", -30m);
        var onlyMaria = await H.AddTransactionAsync("pago maria", -900m);
        await ApplyAsync((await ProposeAsync(maria.Id)).Id);
        (await H.TransactionAsync(mercadonaMaria)).CategoryId.ShouldBe(salary);

        // The rule now only matches "pago maria": the supermarket purchase falls back to the seed rule for supermarkets.
        await SaveRuleAsync("Maria", Contains("pago maria"), $$"""{"setCategory":"{{salary}}"}""", priority: 10, id: maria.Id);
        var applied = await ApplyAsync((await ProposeAsync(maria.Id)).Id);

        applied.ItemCount.ShouldBe(1);
        var moved = await H.TransactionAsync(mercadonaMaria);
        (moved.CategoryId, moved.ClassificationSource).ShouldBe((groceries, ClassificationSource.Rule));
        (await H.TransactionAsync(onlyMaria)).CategoryId.ShouldBe(salary);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AManualChoiceIsNeverOverwrittenByARule_UntilItIsResetToAutomatic()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var leisure = await CategoryIdAsync("leisure");
        var rule = await SaveRuleAsync("Maria", Contains("maria"), $$"""{"setCategory":"{{salary}}"}""");
        var id = await H.AddTransactionAsync("pago maria", -900m);
        await ClassifyAsync(id, category: leisure);

        // The draft has nothing for this movement: a person chose.
        (await H.AskAsync(m => m.Send(new ProposeRuleApply(rule.Id, Ui), Ct))).Code.ShouldBe("nothing-to-change");
        (await H.AskAsync(m => m.Send(new ProposeApplyAllRules(Ui), Ct))).Code.ShouldBe("nothing-to-change");
        (await H.TransactionAsync(id)).CategoryId.ShouldBe(leisure);

        await ClassifyAsync(id, reset: true);

        var row = await H.TransactionAsync(id);
        (row.CategoryId, row.ClassificationSource, row.RuleId, row.ManualLocked).ShouldBe((salary, ClassificationSource.Rule, rule.Id, false));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RunningAllRules_ClassifiesByRuleThenByMcc_ReportsLockedMatches_AndLeavesTheRestUncategorised()
    {
        var byRule = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);
        var byMcc = await H.AddTransactionAsync("TIENDA", -15m, mcc: "5411");
        var neither = await H.AddTransactionAsync("Bizum", 20m);

        var set = await ApplyAsync((await H.AskAsync(m => m.Send(new ProposeApplyAllRules(Ui), Ct))).Value!.Id);

        set.Kind.ShouldBe("RulesApplyAll");
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var rule = await H.TransactionAsync(byRule);
        var mcc = await H.TransactionAsync(byMcc);
        (rule.CategoryId, rule.ClassificationSource).ShouldBe((groceries, ClassificationSource.Rule));
        (mcc.CategoryId, mcc.ClassificationSource, mcc.RuleId).ShouldBe((groceries, ClassificationSource.Mcc, null));
        (await H.TransactionAsync(neither)).CategoryId.ShouldBeNull();
        (await H.TransactionAsync(neither)).MovementType.ShouldBe(MovementType.Income);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PendingMovementsAreClassified_ButOnesABookedMovementReplacedNeverAre()
    {
        var pending = await H.AddTransactionAsync("COMPRA MERCADONA", -40m, status: TransactionStatus.Pending);
        var cancelled = await H.AddTransactionAsync("COMPRA MERCADONA", -40m, status: TransactionStatus.Cancelled);
        var superseded = await H.AddTransactionAsync("COMPRA MERCADONA", -40m, status: TransactionStatus.Superseded);

        await ApplyAsync((await H.AskAsync(m => m.Send(new ProposeApplyAllRules(Ui), Ct))).Value!.Id);

        (await H.TransactionAsync(pending)).CategoryId.ShouldNotBeNull();
        (await H.TransactionAsync(cancelled)).CategoryId.ShouldBeNull();
        (await H.TransactionAsync(superseded)).CategoryId.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARuleThatAddsTags_AddsThem_AndAMansTagsSurviveAReapply()
    {
        var social = await NodeAsync(TreeKind.Tag, "Taxes/Social security");
        var mine = await NodeAsync(TreeKind.Tag, "Mine");
        var rule = await SaveRuleAsync("TGSS", Contains("tgss"), $$"""{"addTags":["{{social}}"]}""");
        var id = await H.AddTransactionAsync("TGSS cotizacion", -250m);
        await ClassifyAsync(id, addTags: [mine]);

        await ApplyAsync((await ProposeAsync(rule.Id)).Id);
        (await H.TagsOfAsync(id)).Select(t => (t.TagId, t.Source)).ShouldBe(new[] { (social, TagSource.Rule), (mine, TagSource.Manual) }.OrderBy(t => t.Item1));

        await H.AskAsync(m => m.Send(new SetRuleEnabled(rule.Id, false, Ui), Ct));
        await ApplyAsync((await ProposeAsync(rule.Id)).Id);

        (await H.TagsOfAsync(id)).Select(t => (t.TagId, t.Source)).ShouldBe([(mine, TagSource.Manual)]);
    }
}
