using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// Which refresh windows are due. Pure, like <c>SyncWindowPlanner</c>: it follows the exchange calendar, so each venue's end-of-day refresh comes <c>eodDelay</c> after its close,
/// whatever daylight-saving time is doing. A window missed by a restart is still planned while it is less than <c>catchUp</c> late. A day without a new bar is a no-op for the job, so
/// there is no holiday calendar.
/// </summary>
public sealed class MarketWindowPlanner(IReadOnlyList<WindowRule> rules, TimeSpan catchUp)
{
    /// <summary>The rules of INV-1: end of day per venue, crypto daily, FX after the ECB publishes, the catalogue weekly, the warm-up nightly, and (INV-4) the fundamentals nightly and the issuer LEIs weekly, and (INV-6) the funnel on Mondays, and (INV-5) the SEC's official accounts nightly.</summary>
    public static MarketWindowPlanner Default(ExchangeCalendar calendar, TimeSpan eodDelay, TimeSpan catchUp)
    {
        var madrid = MarketTimeZones.Resolve("Europe/Madrid");
        var rules = new List<WindowRule>();
        foreach (var venue in calendar.Venues.Where(v => !calendar.Schedule(v).AllDay))
        {
            var schedule = calendar.Schedule(venue);
            rules.Add(new WindowRule(MarketRunKind.EndOfDay, venue, schedule.Zone, schedule.Close.Add(eodDelay), schedule.Days));
        }

        rules.Add(new WindowRule(MarketRunKind.Crypto, "CRYPTO", TimeZoneInfo.Utc, new TimeOnly(0, 30), ExchangeSchedules.EveryDay));
        rules.Add(new WindowRule(MarketRunKind.Fx, "ECB", MarketTimeZones.Resolve("Europe/Berlin"), new TimeOnly(16, 30), ExchangeSchedules.Weekdays));
        rules.Add(new WindowRule(MarketRunKind.Catalogue, "*", madrid, new TimeOnly(3, 0), [DayOfWeek.Sunday]));
        rules.Add(new WindowRule(MarketRunKind.Warmup, "*", madrid, new TimeOnly(4, 0), ExchangeSchedules.EveryDay));
        // INV-4: company accounts nightly at 01:45 (after crypto, far from every end-of-day window, done before Sunday's catalogue) and the issuer LEIs weekly.
        rules.Add(new WindowRule(MarketRunKind.Fundamentals, "*", madrid, new TimeOnly(1, 45), ExchangeSchedules.EveryDay));
        rules.Add(new WindowRule(MarketRunKind.Gleif, "*", madrid, new TimeOnly(4, 30), [DayOfWeek.Sunday]));
        // INV-6: the funnel on Monday morning, after the US Friday close and the weekend's slices of fundamentals. It reads stored data only.
        rules.Add(new WindowRule(MarketRunKind.Funnel, "*", madrid, new TimeOnly(6, 0), [DayOfWeek.Monday]));

        // INV-5: the SEC's official accounts nightly at 03:05, after the fundamentals (01:45, 70 minutes) and cheap when nothing is due; runs are processed one after another, so a long one only delays the next.
        rules.Add(new WindowRule(MarketRunKind.Sec, "*", madrid, new TimeOnly(3, 5), ExchangeSchedules.EveryDay));

        // INV-5 part B: the European register nightly at 04:10, after the SEC's run and the warm-up; it fills its time budget over many nights on the first walk and is short afterwards.
        rules.Add(new WindowRule(MarketRunKind.Esef, "*", madrid, new TimeOnly(4, 10), ExchangeSchedules.EveryDay));

        // Wikidata's industries for European stocks weekly, on Sunday morning after the issuer codes: it only fills what no better source classified.
        rules.Add(new WindowRule(MarketRunKind.Wikidata, "*", madrid, new TimeOnly(5, 0), [DayOfWeek.Sunday]));

        // INV-7: the warning checks nightly at 23:30 Madrid, after the last end-of-day window of the day (New York closes at 22:00 Madrid time, plus the delay) because prices change daily. The ones after a funnel run are queued by the funnel job itself.
        rules.Add(new WindowRule(MarketRunKind.Checks, "*", madrid, new TimeOnly(23, 30), ExchangeSchedules.EveryDay));

        return new MarketWindowPlanner(rules, catchUp);
    }

    public IReadOnlyList<PlannedWindow> Due(DateTimeOffset now)
    {
        var due = new List<PlannedWindow>();
        foreach (var rule in rules)
        {
            var today = ZoneTime.LocalDate(rule.Zone, now);
            var latest = Enumerable.Range(0, 3).Select(back => today.AddDays(-back))
                .Where(date => rule.Days.Contains(date.DayOfWeek))
                .Select(date => ZoneTime.At(rule.Zone, date, rule.Time))
                .Where(instant => instant <= now)
                .DefaultIfEmpty()
                .Max();

            if (latest != default && now - latest <= catchUp)
            {
                due.Add(new PlannedWindow(rule.Kind, rule.Scope, latest));
            }
        }

        return due;
    }
}
