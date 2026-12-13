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

        var headingIndexes = Enumerable.Range(0, lines.Length).Where(i => lines[i].StartsWith(HtmlText.HeadingMark, StringComparison.Ordinal)).ToList();
        var cuts = new List<SectionCut>();
        foreach (var (key, words) in Keywords)
        {
            SectionCut? best = null;
            foreach (var index in headingIndexes)
            {
                var heading = lines[index][HtmlText.HeadingMark.Length..];
                if (heading.Length > 120 || !words.Any(w => heading.Contains(w, StringComparison.OrdinalIgnoreCase)) || NumbersOnly().IsMatch(heading))
                {
                    continue;
                }

                var next = headingIndexes.FirstOrDefault(h => h > index);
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

    [GeneratedRegex(@"^[\d\s\.\|]+$")]
    private static partial Regex NumbersOnly();
}
