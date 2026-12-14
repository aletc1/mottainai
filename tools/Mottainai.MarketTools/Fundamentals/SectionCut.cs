namespace Mottainai.MarketTools.Fundamentals;

/// <summary>One section cut from a report: where it starts, how long it is, and its heading line (generic text such as "Item 1A. Risk Factors", never the body).</summary>
internal sealed record SectionCut(string Key, int Start, int Length, string Heading);
