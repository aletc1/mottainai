namespace Mottainai.Web.Domain.Market;

/// <summary>What queued a market refresh run.</summary>
public enum MarketRunTrigger
{
    Scheduled,
    Admin,
}
