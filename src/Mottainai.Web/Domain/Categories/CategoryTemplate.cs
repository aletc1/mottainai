using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mottainai.Web.Domain.Categories;

/// <summary>
/// The Spanish category taxonomy that is copied into every tenant when it is created (so each family can edit its own copy). It lives in
/// <c>categories.es.json</c>, embedded in the assembly: 18 top-level categories and 61 sub-categories, with a nature (fixed, essential or
/// discretionary) where it makes sense and special non-expense categories for transfers, savings and refunds.
/// </summary>
public static class CategoryTemplate
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly Lazy<IReadOnlyList<CategoryTemplateItem>> Loaded = new(Load);

    public static IReadOnlyList<CategoryTemplateItem> TopLevel => Loaded.Value;

    /// <summary>Every key of the template, top-level and sub-categories.</summary>
    public static IEnumerable<string> Keys => TopLevel.SelectMany(c => c.Children.Select(child => child.Key).Prepend(c.Key));

    private static IReadOnlyList<CategoryTemplateItem> Load()
    {
        using var stream = typeof(CategoryTemplate).Assembly.GetManifestResourceStream("categories.es.json")
            ?? throw new InvalidOperationException("The category template is not embedded.");
        var file = JsonSerializer.Deserialize<TemplateFile>(stream, Json)
            ?? throw new InvalidOperationException("The category template is empty.");

        return file.Categories;
    }

    private sealed record TemplateFile(IReadOnlyList<CategoryTemplateItem> Categories);
}
