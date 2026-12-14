namespace Mottainai.Web.Application.Market;

/// <summary>
/// The order the nightly job fetches fundamentals in: first the stocks whose scheduled results date has just passed since they were last fetched (new accounts are likely), then those never fetched
/// (biggest first), then the stale ones, oldest first. A stock fetched recently and not due is left out; one whose last attempt failed is left alone for a while.
/// </summary>
public static class StalenessOrder
{
    public static IReadOnlyList<FundamentalsCandidate> Order(IEnumerable<FundamentalsCandidate> universe, DateTimeOffset now, DateOnly today, TimeSpan staleAfter, TimeSpan earningsWindow, TimeSpan failureBackoff)
    {
        var ranked = new List<(int Group, DateTimeOffset Key, decimal Size, FundamentalsCandidate Candidate)>();
        foreach (var c in universe)
        {
            if (c.LastErrorCode is not null && c.LastAttemptAt is { } attempt && now - attempt < failureBackoff)
            {
                continue;
            }

            if (c.FetchedAt is not { } fetched)
            {
                ranked.Add((1, DateTimeOffset.MinValue, -(c.MarketCapEur ?? 0m), c));
            }
            else if (c.NextEarningsDate is { } due && due <= today && today.DayNumber - due.DayNumber <= earningsWindow.TotalDays && fetched < new DateTimeOffset(due.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero))
            {
                // The most recent date first: the newest accounts are the ones people open.
                ranked.Add((0, DateTimeOffset.MaxValue - TimeSpan.FromDays(due.DayNumber), 0m, c));
            }
            else if (now - fetched >= staleAfter)
            {
                ranked.Add((2, fetched, 0m, c));
            }
        }

        return [.. ranked.OrderBy(r => r.Group).ThenBy(r => r.Key).ThenBy(r => r.Size).ThenBy(r => r.Candidate.Symbol, StringComparer.Ordinal).Select(r => r.Candidate)];
    }
}
