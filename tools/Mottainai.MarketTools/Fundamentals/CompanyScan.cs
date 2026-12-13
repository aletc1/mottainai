namespace Mottainai.MarketTools.Fundamentals;

/// <summary>What one company's facts say about the concept map: per figure and fiscal year (0 = latest), whether any candidate has a value, and which one first. Aggregates only.</summary>
internal sealed class CompanyScan
{
    public const int Years = 5;

    public bool HasUsGaap { get; set; }

    public bool HasIfrs { get; set; }

    public bool HasAnyAnnual { get; set; }

    public DateOnly? LatestAnnualEnd { get; set; }

    /// <summary>[figure][year] covered by any candidate.</summary>
    public bool[][] Covered { get; set; } = [];

    /// <summary>[figure][candidate]: the candidate covers the latest fiscal year.</summary>
    public bool[][] CandidateCoversLatest { get; set; } = [];

    /// <summary>[figure]: the rank of the first (highest priority) candidate that covers the latest year, -1 when none.</summary>
    public int[] FirstCandidate { get; set; } = [];

    /// <summary>[figure]: the units seen on annual facts of the figure's candidates that are not the expected one.</summary>
    public HashSet<string>[] OtherUnits { get; set; } = [];

    public int YearsOfHistory { get; set; }

    public bool NonCalendarYear { get; set; }

    public bool Has5253WeekYears { get; set; }

    public bool AnnualFormHasShortPeriod { get; set; }

    /// <summary>Annual facts whose <c>fy</c> is not the calendar year of the period end (fy belongs to the filing, not to the period).</summary>
    public int AnnualFactsWithForeignFy { get; set; }

    public int AnnualFacts { get; set; }

    public int FactsWithoutFiled { get; set; }

    public int Facts { get; set; }

    /// <summary>Trap counters over the annual periods of three anchor figures (revenue, net income, total assets), first covering candidate.</summary>
    public int Periods { get; set; }

    public int PeriodsInSeveralFilings { get; set; }

    public int PeriodsRestated { get; set; }

    /// <summary>Periods where the value known one day after the first filing differs from the latest value: the data a ranking as of that day would have used is not the data we hold now.</summary>
    public int PeriodsWherePointInTimeMatters { get; set; }
}
