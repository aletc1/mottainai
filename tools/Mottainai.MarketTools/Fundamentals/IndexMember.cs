namespace Mottainai.MarketTools.Fundamentals;

internal sealed record IndexMember(string Index, string Name, List<string> Isins, string? Lei);
