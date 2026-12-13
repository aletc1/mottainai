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

internal sealed class FigureConcepts
{
    public string Figure { get; set; } = string.Empty;

    /// <summary><c>duration</c> or <c>instant</c>.</summary>
    public string Period { get; set; } = "duration";

    /// <summary><c>USD</c>, <c>shares</c> or <c>USD/shares</c> for US GAAP; the currency of the report for IFRS (null).</summary>
    public string? Unit { get; set; }

    public List<string> Candidates { get; set; } = [];

    /// <summary>The sign convention to apply when the figure is derived (for example capex is reported positive and subtracted).</summary>
    public string? Note { get; set; }
}
