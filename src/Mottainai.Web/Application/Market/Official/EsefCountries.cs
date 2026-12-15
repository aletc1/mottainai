using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>The home region of a company the European register lists: by the country the register states. Every country the register holds is European; one it does not know is <see cref="HomeRegion.Other"/>, never guessed.</summary>
public static class EsefCountries
{
    private static readonly HashSet<string> Europe = new(StringComparer.Ordinal)
    {
        "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE", "IT", "LV", "LT", "LU", "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE",
        "IS", "LI", "NO", "GB", "CH", "UA", "RS", "TR", "AL", "BA", "MK", "ME", "MD", "XK",
    };

    public static HomeRegion RegionOf(string? country) => country is not null && Europe.Contains(country.ToUpperInvariant()) ? HomeRegion.Europe : HomeRegion.Other;

    /// <summary>The countries whose issuers are not on the register today: their accounts stay with Yahoo until the single access point opens (ESAP, July 2027).</summary>
    public static IReadOnlySet<string> NotOnTheRegister { get; } = new HashSet<string>(StringComparer.Ordinal) { "DE", "CH" };
}
