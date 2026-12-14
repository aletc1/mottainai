namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>"In focus since", the consecutive runs in focus and the times a company has entered, worked out from the stored movements of a list (an entry, an exit or a move at each run).</summary>
public static class FocusHistory
{
    /// <param name="events">The company's movements in the list, each with the ordinal of its run (1 for the first published run) and when that run was as of.</param>
    /// <param name="runOrdinal">The ordinal of the run the standing is asked at.</param>
    public static FocusStanding At(IEnumerable<(int Ordinal, DateTimeOffset AsOf, FocusChange Change)> events, int runOrdinal)
    {
        var (inFocus, since, sinceOrdinal, entered) = (false, (DateTimeOffset?)null, 0, 0);
        foreach (var (ordinal, asOf, change) in events.Where(e => e.Ordinal <= runOrdinal).OrderBy(e => e.Ordinal))
        {
            switch (change)
            {
                case FocusChange.Entered:
                    (inFocus, since, sinceOrdinal) = (true, asOf, ordinal);
                    entered++;
                    break;
                case FocusChange.Exited:
                    (inFocus, since, sinceOrdinal) = (false, null, 0);
                    break;
            }
        }

        return new FocusStanding(inFocus, since, inFocus ? runOrdinal - sinceOrdinal + 1 : 0, entered);
    }
}
