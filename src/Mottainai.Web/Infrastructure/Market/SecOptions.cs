namespace Mottainai.Web.Infrastructure.Market;

/// <summary>
/// <c>Market:Sec</c> (INV-5). The SEC asks every automated client to identify itself with a contact: <c>Market--Sec--UserAgent</c> in Key Vault (a project mailbox, never a person's) or user-secrets
/// locally. It is never logged, traced or printed, and without it the source is "not configured" and nothing is asked of the SEC.
/// </summary>
public sealed class SecOptions
{
    /// <summary>For example <c>Mottainai/1.0 (project-mailbox@example.org)</c>. It must carry a mailbox, as the SEC's fair-access policy asks.</summary>
    public string? UserAgent { get; set; }

    /// <summary>The host of the structured data (<c>companyfacts</c>, <c>submissions</c>); changed only to point a test at a fake.</summary>
    public string DataBaseUrl { get; set; } = "https://data.sec.gov";

    /// <summary>The host of the archives (the tickers file, the daily index, the bulk zip and the filings).</summary>
    public string ArchivesBaseUrl { get; set; } = "https://www.sec.gov";

    /// <summary>The job stops at this and reports what it did (the processor runs due runs one after another).</summary>
    public TimeSpan RunTimeBudget { get; set; } = TimeSpan.FromMinutes(60);

    /// <summary>The size of the blocks the bulk file is read in; each is one request, so a larger block means fewer requests against the SEC's ten a second.</summary>
    public int BulkBlockBytes { get; set; } = 4 * 1024 * 1024;

    /// <summary>The bulk file is read again at this age, to reconcile what the weekly passes may have missed.</summary>
    public TimeSpan ReconcileEvery { get; set; } = TimeSpan.FromDays(90);

    /// <summary>A company's own record (industry code, forms) is read again at this age.</summary>
    public TimeSpan ProfileMaxAge { get; set; } = TimeSpan.FromDays(120);

    /// <summary>The tickers file is read again at this age.</summary>
    public TimeSpan TickersMaxAge { get; set; } = TimeSpan.FromDays(7);

    /// <summary>The weekly pass reads the index of the days up to this many days ago (the SEC publishes it late).</summary>
    public int IndexLagDays { get; set; } = 7;

    /// <summary>The most index days one run reads, and the most companies it refreshes after them.</summary>
    public int IndexDaysPerRun { get; set; } = 14;

    public int CompaniesPerRun { get; set; } = 2000;

    /// <summary>Annual reports whose text is stored per night (each is one document of a few megabytes).</summary>
    public int TextsPerRun { get; set; } = 300;

    /// <summary>OpenFIGI lookups per night to link US stocks the SEC's tickers do not reach (a stock with no Yahoo symbol).</summary>
    public int FigiLinksPerRun { get; set; } = 100;

    /// <summary>A document larger than this is not read (the text of a 10-K is a few megabytes).</summary>
    public int MaxDocumentBytes { get; set; } = 40 * 1024 * 1024;

    public bool IsConfigured => UserAgent is { Length: > 0 } ua && ua.Contains('@', StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(ua) && new HttpRequestMessage().Headers.UserAgent.TryParseAdd(ua);
}
