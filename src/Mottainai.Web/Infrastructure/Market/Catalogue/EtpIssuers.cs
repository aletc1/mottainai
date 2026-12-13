namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>The issuer of an ETF, ETC or ETN taken from the start of its name ("ISHARES CORE MSCI WORLD…" is iShares). Unknown starts have no issuer rather than a guess.</summary>
public static class EtpIssuers
{
    private static readonly (string Prefix, string Issuer)[] Known =
    [
        ("ISHARES", "iShares"), ("XTRACKERS", "Xtrackers"), ("VANGUARD", "Vanguard"), ("AMUNDI", "Amundi"), ("SPDR", "SPDR"), ("LYXOR", "Lyxor"), ("INVESCO", "Invesco"),
        ("VANECK", "VanEck"), ("WISDOMTREE", "WisdomTree"), ("UBS", "UBS"), ("HSBC", "HSBC"), ("JPMORGAN", "JPMorgan"), ("GLOBAL X", "Global X"), ("FIRST TRUST", "First Trust"),
        ("FRANKLIN", "Franklin Templeton"), ("L&G", "L&G"), ("BNP", "BNP Paribas"), ("DEKA", "Deka"), ("21SHARES", "21Shares"), ("BITWISE", "Bitwise"), ("DWS", "DWS"),
        ("FIDELITY", "Fidelity"), ("ARK ", "ARK"), ("PIMCO", "PIMCO"), ("STATE STREET", "State Street"), ("ETC GROUP", "ETC Group"), ("EXPAT", "Expat"), ("AXA", "AXA"),
    ];

    public static string? FromName(string name)
    {
        var upper = name.TrimStart().ToUpperInvariant();

        return Known.FirstOrDefault(k => upper.StartsWith(k.Prefix, StringComparison.Ordinal)) is { Issuer: { } issuer } ? issuer : null;
    }
}
