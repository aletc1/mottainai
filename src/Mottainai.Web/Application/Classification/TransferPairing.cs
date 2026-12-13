using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// Finds the two legs of a transfer between the family's own accounts when the bank gives no counterparty IBAN, so the own-account rule cannot see it (docs/classification.md section 8). It
/// only pairs what it can be sure of: a credit and a debit of the same amount and currency on two different accounts, at most <see cref="WindowDays"/> days apart, where each is the other's
/// single closest candidate (a tie or a second candidate means "not sure", and a person decides). Only movements nothing has classified are touched: a rule's or a person's choice is never revisited.
/// </summary>
public static class TransferPairing
{
    public const int WindowDays = 3;

    /// <summary>One movement that may be a leg: its classification today (<paramref name="Before"/>) and the one it would have after the rules (<paramref name="After"/>).</summary>
    public sealed record Leg(Guid Id, Guid AccountId, DateOnly BookingDate, decimal Amount, string Currency, ClassificationState Before, ClassificationState After);

    /// <summary>Nothing has classified it (no rule, no MCC, no person) and it is not a transfer already.</summary>
    public static bool CanBeALeg(ClassificationState state) => !state.Locked && state.Source is null && state.MovementType != MovementType.InternalTransfer;

    public static IReadOnlyList<(Leg Credit, Leg Debit)> Match(IEnumerable<Leg> legs)
    {
        var pairs = new List<(Leg, Leg)>();
        foreach (var group in legs.Where(l => l.Amount != 0 && CanBeALeg(l.After)).GroupBy(l => (l.Currency, Math.Abs(l.Amount))))
        {
            var credits = group.Where(l => l.Amount > 0).ToList();
            var debits = group.Where(l => l.Amount < 0).ToList();
            foreach (var credit in credits)
            {
                if (Nearest(credit, debits) is { } debit && Nearest(debit, credits)?.Id == credit.Id)
                {
                    pairs.Add((credit, debit));
                }
            }
        }

        return pairs;
    }

    /// <summary>What a leg becomes: a movement of the transfer node, put there by the system (so a rule or a person can still replace it), keeping its tags.</summary>
    public static ClassificationState AsTransfer(ClassificationState state, Guid transferCategory) =>
        state with { CategoryId = transferCategory, MovementType = MovementType.InternalTransfer, Source = ClassificationSource.System, RuleId = null };

    /// <summary>The closest leg on another account within the window; null when there is none or two are equally close.</summary>
    private static Leg? Nearest(Leg from, List<Leg> others)
    {
        Leg? best = null;
        var bestDistance = int.MaxValue;
        var tie = false;
        foreach (var other in others)
        {
            var distance = Math.Abs(other.BookingDate.DayNumber - from.BookingDate.DayNumber);
            if (other.AccountId == from.AccountId || distance > WindowDays)
            {
                continue;
            }

            if (distance < bestDistance)
            {
                (best, bestDistance, tie) = (other, distance, false);
            }
            else if (distance == bestDistance)
            {
                tie = true;
            }
        }

        return tie ? null : best;
    }
}
