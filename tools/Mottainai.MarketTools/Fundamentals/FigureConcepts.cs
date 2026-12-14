namespace Mottainai.MarketTools.Fundamentals;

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
