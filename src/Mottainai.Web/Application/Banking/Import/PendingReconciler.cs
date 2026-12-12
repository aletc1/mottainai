using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Transactions;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// Decides which booked movement replaced which pending one when the bank gave it a different reference, date, amount or text (docs/decisions/0008-pending-booked-reconciliation.md). Pure:
/// it works on rows already loaded and returns the pairs, so every rule is tested without a database. The thresholds are constants here, in one place, to be tuned on real data.
/// </summary>
public static class PendingReconciler
{
    public const string TierExact = "T1";
    public const string TierExactAnyText = "T2";
    public const string TierTolerance = "T3";

    /// <summary>A booked date may be this many days before the pending one (a bank that dates the hold a day late)...</summary>
    public const int DaysBefore = 1;

    /// <summary>...and this many days after it.</summary>
    public const int DaysAfter = 10;

    /// <summary>The closest of the two tiers: exact amount and this many days apart or fewer.</summary>
    public const int NearDays = 3;

    /// <summary>A booked amount may differ from the pending one by this share of it (a tip), but never by less than <see cref="ToleranceFloor"/>.</summary>
    public const decimal TolerancePercent = 0.20m;

    public const decimal ToleranceFloor = 2.00m;

    public const double MinSimilarity = 0.5;

    private const int MinTokenLength = 3;

    /// <param name="pending">Pending rows the bank no longer returns.</param>
    /// <param name="booked">Booked rows that may be what they became: rows inserted this run (<c>CreatedAt</c> still unset) or rows created after the pending row was first seen.</param>
    public static IReadOnlyList<PendingMatch> Match(IReadOnlyList<Transaction> pending, IReadOnlyList<Transaction> booked)
    {
        var candidates = new List<(Transaction Pending, Transaction Booked, int Tier, decimal AmountDifference, int DayDelta, double Similarity)>();
        foreach (var p in pending)
        {
            foreach (var b in booked)
            {
                if (b.CreatedAt != default && b.CreatedAt < p.CreatedAt)
                {
                    continue;
                }

                if (Evaluate(p, b) is { } found)
                {
                    candidates.Add((p, b, found.Tier, found.AmountDifference, found.DayDelta, found.Similarity));
                }
            }
        }

        // Deterministic: best tier, then the closest amount, then the closest date, then the most similar text, then the older pending row.
        var usedPending = new HashSet<Guid>();
        var usedBooked = new HashSet<Guid>();
        var matches = new List<PendingMatch>();
        foreach (var c in candidates
                     .OrderBy(c => c.Tier)
                     .ThenBy(c => c.AmountDifference)
                     .ThenBy(c => Math.Abs(c.DayDelta))
                     .ThenByDescending(c => c.Similarity)
                     .ThenBy(c => c.Pending.BookingDate)
                     .ThenBy(c => c.Pending.Id))
        {
            if (usedPending.Contains(c.Pending.Id) || usedBooked.Contains(c.Booked.Id))
            {
                continue;
            }

            usedPending.Add(c.Pending.Id);
            usedBooked.Add(c.Booked.Id);
            matches.Add(new PendingMatch(c.Pending, c.Booked, c.Tier == 1 ? TierExact : c.Tier == 2 ? TierExactAnyText : TierTolerance, c.DayDelta));
        }

        return matches;
    }

    private static (int Tier, decimal AmountDifference, int DayDelta, double Similarity)? Evaluate(Transaction pending, Transaction booked)
    {
        if (pending.Amount.Currency != booked.Amount.Currency || Math.Sign(pending.Amount.Amount) != Math.Sign(booked.Amount.Amount))
        {
            return null;
        }

        var dayDelta = booked.BookingDate.DayNumber - pending.BookingDate.DayNumber;
        if (dayDelta < -DaysBefore || dayDelta > DaysAfter)
        {
            return null;
        }

        var difference = Math.Abs(pending.Amount.Amount - booked.Amount.Amount);
        var similarity = Similarity(pending, booked);
        if (difference == 0)
        {
            return Math.Abs(dayDelta) <= NearDays && similarity >= MinSimilarity ? (1, 0m, dayDelta, similarity) : (2, 0m, dayDelta, similarity);
        }

        var tolerance = Math.Max(Math.Abs(pending.Amount.Amount) * TolerancePercent, ToleranceFloor);

        return difference <= tolerance && similarity >= MinSimilarity ? (3, difference, dayDelta, similarity) : null;
    }

    /// <summary>
    /// Token containment, |A ∩ B| / min(|A|, |B|), over the counterparty and the description, normalised like the content hash, keeping the words of at least three letters (a reference
    /// number or a date in the text changes between the pending and the booked row). Two rows without usable text are taken as alike; one with and one without are not.
    /// </summary>
    public static double Similarity(Transaction a, Transaction b)
    {
        var left = Tokens(a);
        var right = Tokens(b);
        if (left.Count == 0 || right.Count == 0)
        {
            return left.Count == right.Count ? 1.0 : 0.0;
        }

        return (double)left.Intersect(right, StringComparer.Ordinal).Count() / Math.Min(left.Count, right.Count);
    }

    private static HashSet<string> Tokens(Transaction row) =>
        ContentHash.Normalise(string.Join(' ', row.CounterpartyName, row.Description))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= MinTokenLength && t.All(char.IsLetter))
            .ToHashSet(StringComparer.Ordinal);
}
