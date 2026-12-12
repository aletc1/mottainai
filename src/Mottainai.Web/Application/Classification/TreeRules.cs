using System.Text.RegularExpressions;

namespace Mottainai.Web.Application.Classification;

/// <summary>What a node of either tree may be called and look like.</summary>
public static partial class TreeRules
{
    public const int MaxNameLength = 200;
    public const int MaxDepth = 8;
    public const int MaxNodes = 5000;

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColourPattern();

    /// <summary>A name is one to 200 characters and has no <c>/</c>, which separates the levels of a path.</summary>
    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= MaxNameLength && !name.Contains(TreeIndex.Separator, StringComparison.Ordinal);

    public static bool IsValidColour(string? colour) => colour is null || ColourPattern().IsMatch(colour);
}
