namespace Mottainai.Web.Application.Market;

/// <summary>Whether a stored Yahoo symbol is on the stock's home line: its suffix is the home market's. A US stock's symbol has no suffix at all; a share class such as <c>BRK-B</c> is not a suffix.</summary>
public static class HomeLine
{
    public static bool IsOnHomeLine(string symbol, HomeMarket home)
    {
        var dot = symbol.LastIndexOf('.');

        return string.Equals(dot < 0 ? string.Empty : symbol[dot..], home.Suffix, StringComparison.OrdinalIgnoreCase);
    }
}
