using System.IO.Compression;
using System.Xml.Linq;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// ESEF requires every extension concept to be anchored to the base taxonomy: a <c>wider-narrower</c> arc in the extension's definition linkbase from an <c>ifrs-full</c> concept (wider) to
/// the issuer's own (narrower). This reads those arcs from a report package (a zip), so that "the issuer uses its own concept for operating profit" can be told apart from "the issuer
/// does not report it".
/// </summary>
internal static class AnchorScan
{
    private static readonly XNamespace Link = "http://www.xbrl.org/2003/linkbase";
    private static readonly XNamespace Xlink = "http://www.w3.org/1999/xlink";

    /// <summary>Extension concept (prefix:Name) → the base concepts it is anchored to.</summary>
    public static Dictionary<string, HashSet<string>> Read(string packagePath, out int linkbases)
    {
        var anchors = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        linkbases = 0;
        try
        {
            using var archive = ZipFile.OpenRead(packagePath);
            foreach (var entry in archive.Entries.Where(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && e.Length is > 0 and < 30_000_000))
            {
                string text;
                using (var reader = new StreamReader(entry.Open()))
                {
                    text = reader.ReadToEnd();
                }

                if (!text.Contains("wider-narrower", StringComparison.Ordinal))
                {
                    continue;
                }

                linkbases++;
                var document = XDocument.Parse(text);
                // A label is unique only within one extended link, so each link is resolved on its own.
                foreach (var extended in document.Descendants(Link + "definitionLink"))
                {
                    var labels = new Dictionary<string, string?>(StringComparer.Ordinal);
                    foreach (var loc in extended.Elements(Link + "loc"))
                    {
                        labels[(string?)loc.Attribute(Xlink + "label") ?? string.Empty] = Concept((string?)loc.Attribute(Xlink + "href"));
                    }

                    foreach (var arc in extended.Elements(Link + "definitionArc").Where(a => ((string?)a.Attribute(Xlink + "arcrole") ?? string.Empty).EndsWith("wider-narrower", StringComparison.Ordinal)))
                    {
                        var from = labels.GetValueOrDefault((string?)arc.Attribute(Xlink + "from") ?? string.Empty);
                        var to = labels.GetValueOrDefault((string?)arc.Attribute(Xlink + "to") ?? string.Empty);
                        if (from is not null && to is not null && from.StartsWith("ifrs-full:", StringComparison.Ordinal) && !to.StartsWith("ifrs-full:", StringComparison.Ordinal))
                        {
                            if (!anchors.TryGetValue(to, out var set))
                            {
                                anchors[to] = set = new HashSet<string>(StringComparer.Ordinal);
                            }

                            set.Add(from);
                        }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException or IOException)
        {
            linkbases = -1;
        }

        return anchors;
    }

    /// <summary>A schema fragment such as <c>ifrs-full_Revenue</c> or <c>ext_OperatingResult</c> becomes <c>prefix:Name</c> (the first underscore separates the prefix).</summary>
    private static string? Concept(string? href)
    {
        var hash = href?.LastIndexOf('#') ?? -1;
        if (href is null || hash < 0)
        {
            return null;
        }

        var fragment = href[(hash + 1)..];
        var underscore = fragment.IndexOf('_', StringComparison.Ordinal);

        return underscore < 0 ? null : string.Concat(fragment.AsSpan(0, underscore), ":", fragment.AsSpan(underscore + 1));
    }
}
