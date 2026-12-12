using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.UnitTests.Application.Classification;

public class TreeIndexTests
{
    // Housekeeping (Fixed) > Salary (inherits), Taxes (Essential) > Social security; Leisure (Discretionary).
    private readonly Category _housekeeping = Root("Housekeeping", CategoryNature.Fixed);
    private readonly Category _leisure = Root("Leisure", CategoryNature.Discretionary);
    private readonly Category _salary;
    private readonly Category _taxes;
    private readonly Category _social;
    private readonly TreeIndex _index;

    public TreeIndexTests()
    {
        _salary = Child(_housekeeping, "Salary", null);
        _taxes = Child(_housekeeping, "Taxes", CategoryNature.Essential);
        _social = Child(_taxes, "Social security", null);
        _index = new TreeIndex([_social, _leisure, _taxes, _housekeeping, _salary]);
    }

    [Fact]
    public void Subtree_HoldsTheNodeAndEveryDescendant_ButNotASiblingWithAPrefixLikeName()
    {
        _index.SubtreeIds(_housekeeping.Id).ShouldBe([_housekeeping.Id, _salary.Id, _taxes.Id, _social.Id], ignoreOrder: true);
        _index.SubtreeIds(_taxes.Id).ShouldBe([_taxes.Id, _social.Id], ignoreOrder: true);
        _index.SubtreeIds(_leisure.Id).ShouldBe([_leisure.Id]);
        _index.SubtreeIds(Guid.NewGuid()).ShouldBeEmpty();
    }

    [Fact]
    public void IsSelfOrDescendant_IsTrueForTheNodeItselfAndItsDescendantsOnly()
    {
        _index.IsSelfOrDescendant(_social.Id, _housekeeping.Id).ShouldBeTrue();
        _index.IsSelfOrDescendant(_taxes.Id, _taxes.Id).ShouldBeTrue();
        _index.IsSelfOrDescendant(_housekeeping.Id, _social.Id).ShouldBeFalse();
        _index.IsSelfOrDescendant(_leisure.Id, _housekeeping.Id).ShouldBeFalse();
    }

    [Fact]
    public void DisplayPath_JoinsTheNamesFromTheRoot() => _index.DisplayPath(_social.Id).ShouldBe("Housekeeping/Taxes/Social security");

    [Theory]
    [InlineData("Housekeeping/Taxes", true)]
    [InlineData("  housekeeping / TAXES  ", true)]
    [InlineData("Housekeeping/Taxes/Social security", true)]
    [InlineData("Taxes", false)]
    [InlineData("Housekeeping/Missing", false)]
    public void Resolve_WalksTheNames_IgnoringCaseAndSpaces(string path, bool found) => (_index.Resolve(path) is not null).ShouldBe(found);

    [Fact]
    public void Resolve_ReturnsTheRightNode() => _index.Resolve("housekeeping/taxes")!.Id.ShouldBe(_taxes.Id);

    [Fact]
    public void EffectiveNature_IsTheNodesOwn_OrTheClosestAncestors()
    {
        _index.EffectiveNature(_salary.Id).ShouldBe(CategoryNature.Fixed);
        _index.EffectiveNature(_taxes.Id).ShouldBe(CategoryNature.Essential);
        _index.EffectiveNature(_social.Id).ShouldBe(CategoryNature.Essential);
        _index.EffectiveNature(_leisure.Id).ShouldBe(CategoryNature.Discretionary);
    }

    [Fact]
    public void Depth_CountsTheLevelsFromTheRoot()
    {
        TreeIndex.Depth(_housekeeping).ShouldBe(1);
        TreeIndex.Depth(_social).ShouldBe(3);
    }

    [Fact]
    public void ChildNamed_IgnoresCase_AndLooksOnlyAmongSiblings()
    {
        _index.ChildNamed(_housekeeping.Id, "salary")!.Id.ShouldBe(_salary.Id);
        _index.ChildNamed(null, "salary").ShouldBeNull();
    }

    [Theory]
    [InlineData("Salary", true)]
    [InlineData("  x ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("A/B", false)]
    public void Names_NeedTextAndNoSeparator(string name, bool valid) => TreeRules.IsValidName(name).ShouldBe(valid);

    [Fact]
    public void Names_AreLimitedTo200Characters()
    {
        TreeRules.IsValidName(new string('a', 200)).ShouldBeTrue();
        TreeRules.IsValidName(new string('a', 201)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("#a1B2c3", true)]
    [InlineData("red", false)]
    [InlineData("#abc", false)]
    public void Colours_AreSixDigitHex(string? colour, bool valid) => TreeRules.IsValidColour(colour).ShouldBe(valid);

    private static Category Root(string name, CategoryNature? nature)
    {
        var category = new Category { Name = name, Nature = nature, Kind = CategoryKind.Expense };
        category.Path = TreePaths.Root(category.Id);
        return category;
    }

    private static Category Child(Category parent, string name, CategoryNature? nature)
    {
        var category = new Category { Name = name, ParentId = parent.Id, Nature = nature, Kind = parent.Kind };
        category.Path = TreePaths.Child(parent.Path, category.Id);
        return category;
    }
}
