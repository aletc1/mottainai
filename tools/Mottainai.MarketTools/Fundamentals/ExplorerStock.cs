namespace Mottainai.MarketTools.Fundamentals;

/// <summary>A stock the explorer already knows: a Xetra common-stock ISIN or a stock of the curated seed. <c>UsTickers</c> are the tickers of its US listings according to OpenFIGI.</summary>
internal sealed record ExplorerStock(string Isin, string Name, string Mnemonic, string Country, IReadOnlyList<string> UsTickers, bool Resolved);
