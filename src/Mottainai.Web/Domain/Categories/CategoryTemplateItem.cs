using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Categories;

/// <summary>One category of the template. <c>Children</c> is empty for a sub-category (two levels only).</summary>
public sealed record CategoryTemplateItem(
    string Key,
    string Name,
    CategoryKind Kind,
    CategoryNature? Nature,
    string? Icon,
    string? Color,
    int SortOrder,
    IReadOnlyList<CategoryTemplateItem> Children);
