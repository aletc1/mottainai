namespace Mottainai.Web.Application.Market.Official;

/// <summary>The <c>source</c> values of <c>market_fundamental_years</c>, in the order the readers trust them: the official ones over Yahoo's (which is for personal use only).</summary>
public static class AccountSources
{
    public const string Sec = "sec";
    public const string Esef = "esef";
    public const string Yahoo = "yahoo-fundamentals";

    public static readonly IReadOnlyList<string> Preference = [Sec, Esef, Yahoo];

    /// <summary>Sources whose terms allow personal use only; the page and the tools say so.</summary>
    public static bool IsPersonalUse(string source) => source == Yahoo;

    public static bool IsOfficial(string source) => source is Sec or Esef;
}
