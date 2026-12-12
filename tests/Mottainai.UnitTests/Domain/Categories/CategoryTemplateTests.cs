using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.UnitTests.Domain.Categories;

public class CategoryTemplateTests
{
    [Fact]
    public void Template_HasTheExpectedShape()
    {
        CategoryTemplate.TopLevel.Count.ShouldBe(18);
        CategoryTemplate.TopLevel.Sum(c => c.Children.Count).ShouldBeInRange(50, 70);
    }

    [Fact]
    public void Keys_AreUnique_AndSubCategoriesAreNamedAfterTheirParent()
    {
        var keys = CategoryTemplate.Keys.ToList();

        keys.Distinct().Count().ShouldBe(keys.Count);
        foreach (var top in CategoryTemplate.TopLevel)
        {
            top.Children.ShouldAllBe(child => child.Key.StartsWith(top.Key + ".", StringComparison.Ordinal) && child.Children.Count == 0);
        }
    }

    [Fact]
    public void Template_IncludesEveryCategoryTheTaskAsksFor()
    {
        var names = CategoryTemplate.TopLevel.Select(c => c.Name).ToList();

        foreach (var expected in new[]
        {
            "Vivienda", "Suministros", "Alimentación", "Transporte", "Seguros", "Salud", "Educación", "Ocio", "Restaurantes", "Compras",
            "Suscripciones", "Comisiones bancarias", "Impuestos", "Transferencias internas", "Ahorro e inversión", "Reembolsos",
        })
        {
            names.ShouldContain(expected);
        }
    }

    [Fact]
    public void Taxes_HasIbiIvtmMunicipalIrpfAndOthers()
    {
        var taxes = CategoryTemplate.TopLevel.Single(c => c.Key == "taxes");

        taxes.Children.Select(c => c.Name).ShouldBe(["IBI", "IVTM (impuesto de circulación)", "Tasas municipales", "IRPF / AEAT", "Otros impuestos"]);
        taxes.Nature.ShouldBe(CategoryNature.Fixed);
    }

    [Fact]
    public void SpecialNonExpenseCategories_HaveTheirKindAndNoNature()
    {
        foreach (var (key, kind) in new[] { ("internal_transfer", CategoryKind.Transfer), ("savings_investments", CategoryKind.Saving), ("refunds", CategoryKind.Refund), ("income", CategoryKind.Income) })
        {
            var category = CategoryTemplate.TopLevel.Single(c => c.Key == key);

            category.Kind.ShouldBe(kind);
            category.Nature.ShouldBeNull();
        }
    }

    [Fact]
    public void EveryExpenseCategoryWithoutANatureIsOnlyTheUncategorisedOne()
    {
        CategoryTemplate.TopLevel
            .Where(c => c.Kind == CategoryKind.Expense && c.Nature is null)
            .Select(c => c.Key)
            .ShouldBe(["uncategorised"]);
    }
}
