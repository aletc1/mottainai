namespace Mottainai.Web.Infrastructure.Market;

/// <summary>
/// <c>Market:Esef</c> (INV-5 part B): how hard the nightly run works on the European register. The register needs no key and no contact; its pace is the lane <c>Market:Sources:xbrl-org</c>.
/// </summary>
public sealed class EsefOptions
{
    /// <summary>The job stops at this and reports what it did (the processor runs due runs one after another).</summary>
    public TimeSpan RunTimeBudget { get; set; } = TimeSpan.FromMinutes(60);

    /// <summary>Reports the index lists per request (the register allows a thousand).</summary>
    public int IndexPageSize { get; set; } = 1000;

    /// <summary>The index is walked again at this age; the first walk, 28 pages, is resumable.</summary>
    public TimeSpan IndexMaxAge { get; set; } = TimeSpan.FromDays(1);

    /// <summary>Reports whose figures are read in one night (about ten seconds each at the measured rate).</summary>
    public int ReportsPerRun { get; set; } = 400;

    /// <summary>The newest reports of a company that are read (each holds two fiscal years, so six reports reach back to seven or eight years, then the ten the builder keeps need a few more nights).</summary>
    public int ReportsPerCompany { get; set; } = 6;

    /// <summary>The notes of this many of a linked company's latest reports are stored as text.</summary>
    public int TextReportsPerCompany { get; set; } = 2;

    /// <summary>A report larger than this is not read (the largest of 344 sampled was a few tens of megabytes; the buffer is one report at a time).</summary>
    public int MaxReportBytes { get; set; } = 96 * 1024 * 1024;

    /// <summary>A failed report waits this long before it is tried again, and is given up on after <see cref="MaxAttempts"/>.</summary>
    public TimeSpan FailureBackoff { get; set; } = TimeSpan.FromDays(2);

    public int MaxAttempts { get; set; } = 4;
}
