namespace Mottainai.MarketTools.Fundamentals;

/// <summary>A company labelled by hand for the taxonomy accuracy check. The file (<c>.market-data/labels.json</c>) stays local; the report lists name, label and basis.</summary>
internal sealed record LabelledCompany(string Name, string Isin, string? Ticker, string Region, string Sector, string Industry, string Basis);
