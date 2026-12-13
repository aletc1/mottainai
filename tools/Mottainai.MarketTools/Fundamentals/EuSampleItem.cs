namespace Mottainai.MarketTools.Fundamentals;

/// <summary>A European stock of the measured sample: the explorer's Xetra common stocks with a European ISIN, plus the index members. <c>Source</c> is "explorer", "IBEX 35", "EURO STOXX 50" or a mix.</summary>
internal sealed record EuSampleItem(string Isin, string Name, string Country, string Source, string? WikidataLei);
