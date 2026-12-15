namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// "The value known on a day" (INV-3 section 3): of the facts that state the same concept, unit and period, those filed at or before the filing in question, and the latest of them (ties: the
/// larger accession number). A restatement replaces the first value only from its own filing; before it, the first value is the one that was public.
/// </summary>
public static class PointInTime
{
    public static OfficialFact? ValueKnownOn(IEnumerable<OfficialFact> facts, (DateOnly Filed, string Accession) known) =>
        facts.Where(f => Compare(f.Key, known) <= 0).OrderBy(f => f.Key, KeyComparer).LastOrDefault();

    public static int Compare((DateOnly Filed, string Accession) a, (DateOnly Filed, string Accession) b) =>
        a.Filed != b.Filed ? a.Filed.CompareTo(b.Filed) : string.CompareOrdinal(a.Accession, b.Accession);

    public static IComparer<(DateOnly Filed, string Accession)> KeyComparer { get; } = Comparer<(DateOnly Filed, string Accession)>.Create(Compare);
}
