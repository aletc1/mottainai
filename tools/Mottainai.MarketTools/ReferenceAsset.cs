namespace Mottainai.MarketTools;

/// <summary>
/// One asset of the local reference file with the values a person read off the reference screens (<c>expected</c>, flat keys such as <c>annualised</c> or <c>sim.lumpToday</c>)
/// and the date the screens were taken (<c>asOf</c>, the last completed session). The file is git-ignored: the numbers are third-party and never committed.
/// </summary>
internal sealed record ReferenceAsset(string Isin, string Name, string? Symbol, string? AsOf, Dictionary<string, decimal>? Expected);
