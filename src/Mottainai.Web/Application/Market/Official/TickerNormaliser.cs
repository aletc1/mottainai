namespace Mottainai.Web.Application.Market.Official;

/// <summary>One spelling for a ticker so the SEC's list and Yahoo's symbols meet: <c>BRK.B</c>, <c>BRK/B</c> and <c>BRK-B</c> are all <c>BRK-B</c>.</summary>
public static class TickerNormaliser
{
    public static string Normalise(string ticker) =>
        new string([.. ticker.Trim().ToUpperInvariant().Select(c => c is '.' or '/' or ' ' or '_' ? '-' : c)]).Trim('-');
}
