namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>A common stock of the catalogue (Xetra plus Börse Frankfurt) with its home market. <c>MicOrigin</c> is <c>Frankfurt</c> (the file states it) or <c>IsinPrefix</c> (guessed from the ISIN's country).</summary>
internal sealed record StockRow(string Isin, string Name, string? Mic, string MicOrigin, bool InFrankfurt, bool InXetra)
{
    public string Group => HomeMics.GroupOf(Mic);
}
