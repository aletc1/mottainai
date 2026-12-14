namespace Mottainai.MarketTools.Fundamentals;

internal sealed record HeadResult(int Status, long? Length, bool AcceptsRanges, string? LastModified);
