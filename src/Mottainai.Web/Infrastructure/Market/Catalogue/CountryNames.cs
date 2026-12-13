namespace Mottainai.Web.Infrastructure.Market.Catalogue;

/// <summary>Spanish names of the countries an ISIN prefix points to (the card subtitle of a stock before its profile is known). An unknown code has no name rather than a wrong one.</summary>
public static class CountryNames
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ES"] = "España", ["DE"] = "Alemania", ["US"] = "Estados Unidos", ["FR"] = "Francia", ["GB"] = "Reino Unido", ["IE"] = "Irlanda", ["LU"] = "Luxemburgo", ["NL"] = "Países Bajos",
        ["IT"] = "Italia", ["CH"] = "Suiza", ["BE"] = "Bélgica", ["PT"] = "Portugal", ["AT"] = "Austria", ["FI"] = "Finlandia", ["SE"] = "Suecia", ["DK"] = "Dinamarca", ["NO"] = "Noruega",
        ["CA"] = "Canadá", ["JP"] = "Japón", ["CN"] = "China", ["AU"] = "Australia", ["BR"] = "Brasil", ["IL"] = "Israel", ["KY"] = "Islas Caimán", ["BM"] = "Bermudas", ["JE"] = "Jersey",
        ["GG"] = "Guernsey", ["PL"] = "Polonia", ["GR"] = "Grecia", ["CZ"] = "Chequia", ["HU"] = "Hungría", ["MX"] = "México", ["IN"] = "India", ["KR"] = "Corea del Sur", ["SG"] = "Singapur",
        ["HK"] = "Hong Kong", ["ZA"] = "Sudáfrica", ["TW"] = "Taiwán",
    };

    public static string? FromIsin(string? isin) => isin is { Length: >= 2 } && Names.TryGetValue(isin[..2], out var name) ? name : null;
}
