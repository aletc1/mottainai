using System.Text.RegularExpressions;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Cuts an ESEF annual report (the full report, in the issuer's language) into business, risks and outlook by multilingual heading keywords. Headings are the h1 to h6 elements when the
/// report has them; many reports converted from PDF have none, which the probe counts as "no structure" and reports as such.
/// </summary>
internal static partial class EsefSections
{
    private static readonly Dictionary<string, string[]> Keywords = new(StringComparer.Ordinal)
    {
        ["business"] = ["business model", "our business", "business overview", "modelo de negocio", "actividades", "geschäftsmodell", "geschäftstätigkeit", "modèle d'affaires", "activité", "modello di business", "attività del gruppo", "bedrijfsmodel", "verksamhet", "affärsmodell", "forretningsmodel", "virksomhed", "liiketoimintamalli", "modelo de negócio", "model biznesowy", "επιχειρηματικό μοντέλο"],
        ["risks"] = ["risk", "riesgo", "risiko", "risiken", "risque", "rischi", "risico", "risker", "risici", "riscos", "ryzyk", "κίνδυν"],
        ["outlook"] = ["outlook", "perspectivas", "evolución previsible", "ausblick", "prognose", "perspectives", "prospettive", "evoluzione prevedibile", "vooruitzichten", "framtidsutsikter", "udsigter", "näkymät", "perspetivas", "perspektywy", "προοπτικ"],
    };

    public static (List<SectionCut> Cuts, int HeadingTags) Cut(string text)
    {
        var lines = text.Split('\n');
        var offsets = new int[lines.Length];
        var position = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            offsets[i] = position;
            position += lines[i].Length + 1;
        }

        var headingIndexes = Enumerable.Range(0, lines.Length).Where(i => IsHeading(lines[i])).ToList();
        var cuts = new List<SectionCut>();
        foreach (var (key, words) in Keywords)
        {
            SectionCut? best = null;
            foreach (var index in headingIndexes)
            {
                var heading = lines[index][(lines[index].IndexOf("# ", StringComparison.Ordinal) + 2)..];
                if (heading.Length > 120 || !words.Any(w => heading.Contains(w, StringComparison.OrdinalIgnoreCase)) || NumbersOnly().IsMatch(heading))
                {
                    continue;
                }

                // A section runs to the next heading of the same or a higher level: its own subheadings belong to it.
                var level = Level(lines[index]);
                var next = headingIndexes.FirstOrDefault(h => h > index && Level(lines[h]) <= level);
                var end = next == 0 ? text.Length : offsets[next];
                var cut = new SectionCut(key, offsets[index], end - offsets[index], heading.Length > 80 ? heading[..80] : heading);
                if (best is null || cut.Length > best.Length)
                {
                    best = cut;
                }
            }

            if (best is not null)
            {
                cuts.Add(best);
            }
        }

        return (cuts, headingIndexes.Count);
    }

    private static bool IsHeading(string line) => line.StartsWith(HtmlText.HeadingMark, StringComparison.Ordinal) && line.Length > HtmlText.HeadingMark.Length + 1 && char.IsDigit(line[HtmlText.HeadingMark.Length]);

    private static int Level(string line) => line[HtmlText.HeadingMark.Length] - '0';

    [GeneratedRegex(@"^[\d\s\.\|]+$")]
    private static partial Regex NumbersOnly();
}
