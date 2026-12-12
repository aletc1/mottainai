using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Enums;
using static Mottainai.UnitTests.Application.Classification.RuleTestKit;

namespace Mottainai.UnitTests.Application.Classification;

/// <summary>The precedence of docs/decisions/0012-classification-precedence.md: Manual (locked) over Rule over MCC over System.</summary>
public class ClassificationEngineTests
{
    private static readonly Guid Salary = Guid.NewGuid();
    private static readonly Guid Taxes = Guid.NewGuid();
    private static readonly Guid Groceries = Guid.NewGuid();
    private static readonly Guid Transfers = Guid.NewGuid();
    private static readonly Guid Archived = Guid.NewGuid();
    private static readonly Guid TagA = Guid.NewGuid();
    private static readonly Guid TagB = Guid.NewGuid();
    private static readonly Guid ArchivedTag = Guid.NewGuid();

    private static readonly ClassificationState None = new(null, MovementType.Expense, null, null, false, []);

    private static ClassificationContext Context(string? mccCategoryKey = null) =>
        new()
        {
            ActiveCategories = new HashSet<Guid> { Salary, Taxes, Groceries, Transfers },
            ActiveTags = new HashSet<Guid> { TagA, TagB },
            CategoryKinds = new Dictionary<Guid, CategoryKind> { [Salary] = CategoryKind.Expense, [Taxes] = CategoryKind.Expense, [Groceries] = CategoryKind.Expense, [Transfers] = CategoryKind.Transfer, [Archived] = CategoryKind.Expense },
            Mcc = new MccResolver([new Web.Domain.Entities.MccRange { MccFrom = 5411, MccTo = 5411, CategoryKey = "groceries" }], mccCategoryKey is null ? new Dictionary<string, Guid>() : new Dictionary<string, Guid> { [mccCategoryKey] = Groceries }),
        };

    private static CompiledRule Rule(string text, int priority, Guid? category = null, Guid[]? tags = null, MovementType? movement = null)
    {
        var actions = new RuleActions(category, tags ?? [], movement);
        return new CompiledRule(Guid.NewGuid(), 1, text, priority, Compile(One("description", "contains", $"\"{text}\"")), actions);
    }

    [Fact]
    public void ARuleSetsTheCategory_ItsSource_AndItself()
    {
        var rule = Rule("tgss", 10, Taxes);

        var result = ClassificationEngine.Evaluate(Row(description: "TGSS marzo"), None, [rule], Context());

        (result.CategoryId, result.Source, result.RuleId).ShouldBe((Taxes, ClassificationSource.Rule, rule.Id));
    }

    [Fact]
    public void TheFirstMatchingRuleWithACategoryWins_ByTheOrderItIsGiven()
    {
        var high = Rule("pago", 10, Taxes);
        var low = Rule("pago", 20, Salary);

        ClassificationEngine.Evaluate(Row(description: "pago"), None, [high, low], Context()).CategoryId.ShouldBe(Taxes);
        ClassificationEngine.Evaluate(Row(description: "pago"), None, [low, high], Context()).CategoryId.ShouldBe(Salary);
    }

    [Fact]
    public void ARuleWithoutACategoryDoesNotBlockALaterOneThatHasIt()
    {
        var tagsOnly = Rule("pago", 10, tags: [TagA]);
        var withCategory = Rule("pago", 20, Taxes);

        var result = ClassificationEngine.Evaluate(Row(description: "pago"), None, [tagsOnly, withCategory], Context());

        result.CategoryId.ShouldBe(Taxes);
        result.Tags.Select(t => t.TagId).ShouldBe([TagA]);
    }

    [Fact]
    public void AManualChoice_IsNeverOverwritten_NotTheCategoryNorTheMovementType()
    {
        var manual = new ClassificationState(Groceries, MovementType.Saving, ClassificationSource.Manual, null, true, []);
        var rule = Rule("tgss", 10, Taxes, movement: MovementType.InternalTransfer);

        var result = ClassificationEngine.Evaluate(Row(description: "tgss"), manual, [rule], Context());

        (result.CategoryId, result.MovementType, result.Source, result.Locked).ShouldBe((Groceries, MovementType.Saving, ClassificationSource.Manual, true));
    }

    [Fact]
    public void ALockedMovement_StillGetsRuleTags_BecauseTagsCrossCut()
    {
        var manual = new ClassificationState(Groceries, MovementType.Expense, ClassificationSource.Manual, null, true, []);
        var rule = Rule("tgss", 10, Taxes, tags: [TagA]);

        var result = ClassificationEngine.Evaluate(Row(description: "tgss"), manual, [rule], Context());

        result.CategoryId.ShouldBe(Groceries);
        result.Tags.ShouldBe([new TagState(TagA, TagSource.Rule, rule.Id)]);
    }

    [Fact]
    public void AManualSourceCountsAsLocked_EvenIfTheFlagIsMissing()
    {
        var state = new ClassificationState(Groceries, MovementType.Expense, ClassificationSource.Manual, null, false, []);

        ClassificationEngine.Evaluate(Row(description: "tgss"), state, [Rule("tgss", 10, Taxes)], Context()).CategoryId.ShouldBe(Groceries);
    }

    [Fact]
    public void TagsCombineAsAUnion_AndTheHighestPriorityRuleOwnsASharedTag()
    {
        var first = Rule("pago", 10, tags: [TagA]);
        var second = Rule("pago", 20, tags: [TagA, TagB]);

        var result = ClassificationEngine.Evaluate(Row(description: "pago"), None, [first, second], Context());

        result.Tags.ShouldBe(new[] { new TagState(TagA, TagSource.Rule, first.Id), new TagState(TagB, TagSource.Rule, second.Id) }.OrderBy(t => t.TagId));
    }

    [Fact]
    public void APersonsTagIsNeverRemoved_NorReplacedByARuleTag()
    {
        var manualTag = new TagState(TagA, TagSource.Manual, null);
        var state = None with { Tags = [manualTag] };

        var result = ClassificationEngine.Evaluate(Row(description: "nothing here"), state, [Rule("pago", 10, tags: [TagA, TagB])], Context());
        var matched = ClassificationEngine.Evaluate(Row(description: "pago"), state, [Rule("pago", 10, tags: [TagA, TagB])], Context());

        result.Tags.ShouldBe([manualTag]);
        matched.Tags.Single(t => t.TagId == TagA).Source.ShouldBe(TagSource.Manual);
        matched.Tags.Single(t => t.TagId == TagB).Source.ShouldBe(TagSource.Rule);
    }

    [Fact]
    public void ARuleTag_IsRemovedWhenNoRuleAddsItAnyMore()
    {
        var stale = new TagState(TagA, TagSource.Rule, Guid.NewGuid());
        var state = None with { Tags = [stale] };

        ClassificationEngine.Evaluate(Row(description: "unrelated"), state, [Rule("pago", 10, tags: [TagB])], Context()).Tags.ShouldBeEmpty();
    }

    [Fact]
    public void ATagThatIsArchived_IsNotAdded()
    {
        var rule = Rule("pago", 10, tags: [ArchivedTag, TagA]);

        ClassificationEngine.Evaluate(Row(description: "pago"), None, [rule], Context()).Tags.Select(t => t.TagId).ShouldBe([TagA]);
    }

    [Fact]
    public void WithNoRule_TheMccMapClassifiesIt()
    {
        var result = ClassificationEngine.Evaluate(Row(mcc: "5411"), None, [], Context("groceries"));

        (result.CategoryId, result.Source, result.RuleId).ShouldBe((Groceries, ClassificationSource.Mcc, null));
    }

    [Fact]
    public void ARuleBeatsTheMccMap()
    {
        var result = ClassificationEngine.Evaluate(Row(mcc: "5411", description: "tgss"), None, [Rule("tgss", 10, Taxes)], Context("groceries"));

        (result.CategoryId, result.Source).ShouldBe((Taxes, ClassificationSource.Rule));
    }

    [Fact]
    public void AnMccWhoseCategoryIsMissingOrArchived_ClassifiesNothing()
    {
        ClassificationEngine.Evaluate(Row(mcc: "5411"), None, [], Context()).CategoryId.ShouldBeNull();
        ClassificationEngine.Evaluate(Row(mcc: "9999"), None, [], Context("groceries")).CategoryId.ShouldBeNull();
    }

    [Fact]
    public void ASystemClassification_StaysUntilARuleOrTheMccReplacesIt()
    {
        var system = new ClassificationState(Groceries, MovementType.Expense, ClassificationSource.System, null, false, []);

        var kept = ClassificationEngine.Evaluate(Row(description: "unrelated"), system, [Rule("tgss", 10, Taxes)], Context());
        var byRule = ClassificationEngine.Evaluate(Row(description: "tgss"), system, [Rule("tgss", 10, Taxes)], Context());

        (kept.CategoryId, kept.Source).ShouldBe((Groceries, ClassificationSource.System));
        (byRule.CategoryId, byRule.Source).ShouldBe((Taxes, ClassificationSource.Rule));
    }

    [Fact]
    public void WhenNothingMatchesAnymore_AMovementClassifiedByARuleBecomesUncategorised()
    {
        var state = new ClassificationState(Taxes, MovementType.Expense, ClassificationSource.Rule, Guid.NewGuid(), false, []);

        var result = ClassificationEngine.Evaluate(Row(description: "unrelated"), state, [], Context());

        (result.CategoryId, result.Source, result.RuleId).ShouldBe((null, null, null));
    }

    [Fact]
    public void ARuleThatPointsAtAnArchivedCategory_DoesNothingForTheCategory_SoTheMccTakesOver()
    {
        var rule = Rule("tgss", 10, Archived);

        var result = ClassificationEngine.Evaluate(Row(description: "tgss", mcc: "5411"), None, [rule], Context("groceries"));

        (result.CategoryId, result.Source).ShouldBe((Groceries, ClassificationSource.Mcc));
    }

    [Fact]
    public void MovementType_FollowsTheSign_TheCategoryKind_OrTheRule()
    {
        ClassificationEngine.Evaluate(Row(amount: -5), None, [], Context()).MovementType.ShouldBe(MovementType.Expense);
        ClassificationEngine.Evaluate(Row(amount: 5, type: MovementType.Expense), None, [], Context()).MovementType.ShouldBe(MovementType.Income);

        var toTransfers = Rule("move", 10, Transfers);
        ClassificationEngine.Evaluate(Row(description: "move"), None, [toTransfers], Context()).MovementType.ShouldBe(MovementType.InternalTransfer);

        var refund = Rule("back", 10, Taxes, movement: MovementType.Refund);
        var result = ClassificationEngine.Evaluate(Row(description: "back", amount: 20), None, [refund], Context());
        (result.MovementType, result.CategoryId).ShouldBe((MovementType.Refund, Taxes));
    }

    [Fact]
    public void Evaluating_IsIdempotent()
    {
        var rules = new[] { Rule("tgss", 10, Taxes, [TagA]), Rule("pago", 20, Salary, [TagB]) };
        var row = Row(description: "pago tgss");

        var once = ClassificationEngine.Evaluate(row, None, rules, Context());
        var twice = ClassificationEngine.Evaluate(row, once, rules, Context());

        twice.SameAs(once).ShouldBeTrue();
    }

    [Fact]
    public void States_AreComparedWithoutTheChangeSet()
    {
        var a = None with { ChangeSetId = Guid.NewGuid() };
        var b = None with { ChangeSetId = Guid.NewGuid() };

        a.SameAs(b).ShouldBeTrue();
        a.SameAs(None with { CategoryId = Taxes }).ShouldBeFalse();
        a.SameAs(None with { Tags = [new TagState(TagA, TagSource.Manual, null)] }).ShouldBeFalse();
    }
}
