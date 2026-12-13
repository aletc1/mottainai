namespace Mottainai.Web.Application.Market;

public static class MarketLinks
{
    /// <summary>The page of an instrument at the broker. The address form is NOT verified (INV-1 could not read the broker's site): check it before relying on the button.</summary>
    public static string? BrokerUrl(string? isin) => isin is null ? null : $"https://app.traderepublic.com/instrument/{Uri.EscapeDataString(isin)}";
}
