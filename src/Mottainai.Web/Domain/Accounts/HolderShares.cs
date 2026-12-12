namespace Mottainai.Web.Domain.Accounts;

/// <summary>
/// The shares of an account's holders sum to exactly 1 (four decimals), so the per-person totals add up to the family total and a joint
/// account's amounts are split, never counted for each holder.
/// </summary>
public static class HolderShares
{
    public static void Validate(IReadOnlyCollection<(Guid UserId, decimal Share)> holders)
    {
        if (holders.Count == 0)
        {
            throw new ArgumentException("An account needs at least one holder.", nameof(holders));
        }

        if (holders.Select(h => h.UserId).Distinct().Count() != holders.Count)
        {
            throw new ArgumentException("A holder appears twice.", nameof(holders));
        }

        if (holders.Any(h => h.Share <= 0m || h.Share > 1m || decimal.Round(h.Share, 4) != h.Share))
        {
            throw new ArgumentException("Each share is above 0, at most 1, with up to four decimals.", nameof(holders));
        }

        if (holders.Sum(h => h.Share) != 1m)
        {
            throw new ArgumentException("The shares of an account must sum to 1.", nameof(holders));
        }
    }

    /// <summary>An equal split in which the first holder takes the rounding remainder, so the shares sum to exactly 1.</summary>
    public static IReadOnlyList<(Guid UserId, decimal Share)> EqualSplit(IReadOnlyList<Guid> userIds)
    {
        if (userIds.Count == 0)
        {
            throw new ArgumentException("An account needs at least one holder.", nameof(userIds));
        }

        var each = decimal.Round(1m / userIds.Count, 4, MidpointRounding.ToZero);
        var first = 1m - (each * (userIds.Count - 1));

        return userIds.Select((id, index) => (id, index == 0 ? first : each)).ToList();
    }
}
