using System.Net;
using System.Text.RegularExpressions;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>A report's HTML as plain lines. Heading elements (h1 to h6) are kept as lines that start with <see cref="HeadingMark"/>, the level and "# " (for example "##H2# Risks"); the hidden iXBRL header and scripts are dropped.</summary>
internal static partial class HtmlText
{
    public const string HeadingMark = "##H";

    public static string ToText(string html)
    {
        var text = HiddenHeader().Replace(html, " ");
        text = ScriptsAndStyles().Replace(text, " ");
        text = HeadingOpen().Replace(text, m => "\n" + HeadingMark + m.Groups[1].Value + "# ");
        text = Blocks().Replace(text, "\n");
        text = Cells().Replace(text, " | ");
        text = Tags().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text).Replace(' ', ' ').Replace(' ', ' ').Replace('​', ' ');
        var lines = text.Split('\n').Select(l => Spaces().Replace(l, " ").Trim()).Where(l => l.Length > 0);

        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"<ix:header>.*?</ix:header>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HiddenHeader();

    [GeneratedRegex(@"<(script|style)\b.*?</\1>|<!--.*?-->", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex ScriptsAndStyles();

    [GeneratedRegex(@"<h([1-6])\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex HeadingOpen();

    [GeneratedRegex(@"</(p|div|h[1-6]|tr|li|table|section|article)>|<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex Blocks();

    [GeneratedRegex(@"</t[dh]>", RegexOptions.IgnoreCase)]
    private static partial Regex Cells();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"[ \t\r]+")]
    private static partial Regex Spaces();
}
