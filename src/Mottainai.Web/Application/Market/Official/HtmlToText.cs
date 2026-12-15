using System.Net;
using System.Text;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// Turns the HTML of a filing into plain text without a parser: tags are dropped, block tags and line breaks become line breaks, table cells are separated by a bar, and scripts, styles, comments and
/// the inline-XBRL header are removed with their content. Entities are decoded and blank lines collapsed. One pass over the string; the text is third-party and is never rendered as HTML.
/// </summary>
public static class HtmlToText
{
    private static readonly HashSet<string> Block = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "br", "tr", "li", "ul", "ol", "table", "h1", "h2", "h3", "h4", "h5", "h6", "section", "article", "header", "footer", "blockquote", "hr", "pre",
    };

    private static readonly string[] Dropped = ["script", "style", "ix:header", "head"];

    public static string Convert(string html)
    {
        var builder = new StringBuilder(html.Length / 2);
        var i = 0;
        while (i < html.Length)
        {
            if (html[i] != '<')
            {
                var next = html.IndexOf('<', i);
                builder.Append(next < 0 ? html.AsSpan(i) : html.AsSpan(i, next - i));
                i = next < 0 ? html.Length : next;
                continue;
            }

            if (string.CompareOrdinal(html, i, "<!--", 0, 4) == 0)
            {
                var close = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                i = close < 0 ? html.Length : close + 3;
                continue;
            }

            var end = html.IndexOf('>', i + 1);
            if (end < 0)
            {
                break;
            }

            var tag = html.AsSpan(i + 1, end - i - 1);
            var closing = tag.Length > 0 && tag[0] == '/';
            var name = TagName(closing ? tag[1..] : tag);
            i = end + 1;
            if (!closing && Dropped.Contains(name, StringComparer.OrdinalIgnoreCase) && !tag.EndsWith("/"))
            {
                var closeTag = $"</{name}";
                var close = html.IndexOf(closeTag, i, StringComparison.OrdinalIgnoreCase);
                var after = close < 0 ? -1 : html.IndexOf('>', close);
                i = after < 0 ? html.Length : after + 1;
                continue;
            }

            if (Block.Contains(name))
            {
                builder.Append('\n');
            }
            else if (closing && (name.Equals("td", StringComparison.OrdinalIgnoreCase) || name.Equals("th", StringComparison.OrdinalIgnoreCase)))
            {
                builder.Append(" | ");
            }
        }

        return Tidy(WebUtility.HtmlDecode(builder.ToString()));
    }

    private static string TagName(ReadOnlySpan<char> tag)
    {
        var length = 0;
        while (length < tag.Length && !char.IsWhiteSpace(tag[length]) && tag[length] != '/')
        {
            length++;
        }

        return tag[..length].ToString();
    }

    private static string Tidy(string text)
    {
        var lines = text.Replace(' ', ' ').Split('\n')
            .Select(line => string.Join(' ', line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries)).Trim())
            .Where(line => line.Length > 0 && line != "|");

        return string.Join('\n', lines);
    }
}
