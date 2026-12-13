namespace Mottainai.MarketTools.Fundamentals;

/// <summary>A draft concept map: for each figure, the candidate concepts in priority order, and whether it is a flow (a period) or a balance (an instant).</summary>
internal sealed class ConceptMap
{
    public string Taxonomy { get; set; } = string.Empty;

    public List<FigureConcepts> Figures { get; set; } = [];

    /// <summary>IFRS only: concepts that show whether the income statement is by function or by nature.</summary>
    public Dictionary<string, List<string>> Markers { get; set; } = [];

    public static ConceptMap Load(string file) => Drafts.Read<ConceptMap>(file);
}
