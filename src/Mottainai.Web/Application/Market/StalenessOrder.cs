namespace Mottainai.Web.Application.Market;

/// <summary>
/// The order the nightly job fetches fundamentals in: first the stocks whose scheduled results date has just passed since they were last fetched (new accounts are likely), then those never fetched
/// (biggest first), then the stale ones, oldest first; the stocks an official source already carries come last of all. A stock fetched recently and not due is left out; one whose last attempt failed is left alone for a while.
/// </summary>
public static class StalenessOrder
{
    public static IReadOnlyList<FundamentalsCandidate> Order(IEnumerable<FundamentalsCandidate> universe, DateTimeOffset now, DateOnly today, TimeSpan staleAfter, TimeSpan earningsWindow, TimeSpan failureBackoff)
    {
        var ranked = new List<(int Official, int Group, DateTimeOffset Key, decimal Size, FundamentalsCandidate Candidate)>();
        foreach (var c in universe)
        {
            if (c.LastErrorCode is not null && c.LastAttemptAt is { } attempt && now - attempt < failureBackoff)
            {
                continue;
            }

            if (c.FetchedAt is not { } fetched)
            {
                ranked.Add((Official(c), 1, DateTimeOffset.MinValue, -(c.MarketCapEur ?? 0m), c));
            }
            else if (c.NextEarningsDate is { } due && due <= today && today.DayNumber - due.DayNumber <= earningsWindow.TotalDays && fetched < new DateTimeOffset(due.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero))
            {
                // The most recent date first: the newest accounts are the ones people open.
                ranked.Add((Official(c), 0, DateTimeOffset.MaxValue - TimeSpan.FromDays(due.DayNumber), 0m, c));
            }
            else if (now - fetched >= staleAfter)
            {
                ranked.Add((Official(c), 2, fetched, 0m, c));
            }
        }

        // Stocks whose accounts an official source carries come after every other (INV-5): the lane is for Germany, Switzerland and the regions no bulk source reaches.
        static int Official(FundamentalsCandidate c) => c.HasOfficialAccounts ? 1 : 0;

        return [.. ranked.OrderBy(r => r.Official).ThenBy(r => r.Group).ThenBy(r => r.Key).ThenBy(r => r.Size).ThenBy(r => r.Candidate.Symbol, StringComparer.Ordinal).Select(r => r.Candidate)];
    }
}
