namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// "The value known on date X": of the facts that state the same period of the same concept and unit, keep those filed on or before X and take the latest filed (a restatement
/// replaces the first value only from its own filing date on). Facts without a <c>filed</c> date can never be used for a ranking as of a date, so they are left out.
/// </summary>
internal static class PointInTime
{
    public static FactEntry? ValueKnownOn(IEnumerable<FactEntry> facts, DateOnly start, DateOnly end, DateOnly asOf) =>
        facts.Where(f => f.Start == start && f.End == end && f.Filed is { } filed && filed <= asOf)
            .OrderByDescending(f => f.Filed).ThenByDescending(f => f.Accession, StringComparer.Ordinal).FirstOrDefault();

    public static FactEntry? ValueKnownOnInstant(IEnumerable<FactEntry> facts, DateOnly end, DateOnly asOf) =>
        facts.Where(f => f.Start is null && f.End == end && f.Filed is { } filed && filed <= asOf)
            .OrderByDescending(f => f.Filed).ThenByDescending(f => f.Accession, StringComparer.Ordinal).FirstOrDefault();
}
