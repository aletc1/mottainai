namespace Mottainai.Web.Infrastructure.Classification;

/// <summary>Configuration section <c>Classification</c>: the limits of change sets (docs/classification.md).</summary>
public sealed class ClassificationOptions
{
    public const string SectionName = "Classification";

    /// <summary>A draft expires after this long.</summary>
    public TimeSpan DraftLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>The most movements a change set proposed from the screens may change (applying a rule to a whole history).</summary>
    public int MaxItemsUi { get; set; } = 50_000;

    /// <summary>The most movements a change set proposed through the MCP server may change: a model proposes, a person confirms, so the batch stays reviewable.</summary>
    public int MaxItemsMcp { get; set; } = 2_000;
}
