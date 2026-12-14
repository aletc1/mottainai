namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>What a Yahoo call came back with. <c>Body</c> is only set for a 200. <c>NotMeasured</c> means the call was refused or never made: never a "no".</summary>
internal sealed record Reply(int Status, string? Body, bool FromCache, bool NotMeasured = false)
{
    public bool Ok => Status == 200 && Body is not null;
}
