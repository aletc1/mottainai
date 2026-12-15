namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// The SEC's public data (INV-5): the list of tickers, a company's own record, its facts, the daily index, the main document of a filing, and the bulk file of every company's facts. Fair access:
/// an identifying <c>User-Agent</c> and no more than ten requests a second, which is why only the scheduled run calls it (never a person's request). Failures are
/// <see cref="MarketSourceException"/>s with a technical code.
/// </summary>
public interface ISecFilingsSource
{
    /// <summary>False until the contact the SEC asks for is configured; every call then fails with <c>not-configured</c>.</summary>
    bool IsConfigured { get; }

    Task<IReadOnlyList<SecTicker>> GetTickersAsync(CancellationToken cancellationToken);

    Task<SecSubmission?> GetSubmissionAsync(string cik, CancellationToken cancellationToken);

    Task<CompanyFacts?> GetCompanyFactsAsync(string cik, ConceptMap map, CancellationToken cancellationToken);

    /// <summary>The day's index, or null when none was published (a weekend, a holiday, or a day not yet out).</summary>
    Task<IReadOnlyList<SecIndexEntry>?> GetDailyIndexAsync(DateOnly day, CancellationToken cancellationToken);

    /// <summary>The main document of a filing as HTML, or null when it cannot be had.</summary>
    Task<string?> GetFilingDocumentAsync(string cik, string accession, string primaryDocument, CancellationToken cancellationToken);

    /// <summary>
    /// Reads the bulk file of every company's facts one entry at a time (the file is read by ranges, never kept), calling <paramref name="handler"/> for each company <paramref name="wanted"/> accepts.
    /// The handler returns false to stop (the time budget). Returns whether every entry was seen.
    /// </summary>
    Task<bool> ReadBulkCompanyFactsAsync(ConceptMap map, Func<string, bool> wanted, Func<string, CompanyFacts, Task<bool>> handler, CancellationToken cancellationToken);
}
