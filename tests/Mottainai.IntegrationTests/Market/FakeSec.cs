using Mottainai.Web.Application.Market.Official;

namespace Mottainai.IntegrationTests.Market;

/// <summary>An in-memory SEC: the lists and records a test puts in it, and a log of what was asked. Everything in it is invented.</summary>
internal sealed class FakeSec : ISecFilingsSource
{
    public bool IsConfigured { get; set; } = true;

    public List<SecTicker> Tickers { get; } = [];

    public Dictionary<string, SecSubmission> Submissions { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, CompanyFacts> Facts { get; } = new(StringComparer.Ordinal);

    public Dictionary<DateOnly, List<SecIndexEntry>> Index { get; } = [];

    /// <summary>The HTML of a filing's main document by accession.</summary>
    public Dictionary<string, string> Documents { get; } = new(StringComparer.Ordinal);

    /// <summary>Called with the CIK of each company the bulk file yields, before its handler runs (a test moves the clock here).</summary>
    public Action<string>? OnBulkEntry { get; set; }

    public List<string> Calls { get; } = [];

    public Task<IReadOnlyList<SecTicker>> GetTickersAsync(CancellationToken cancellationToken)
    {
        Calls.Add("tickers");

        return Task.FromResult<IReadOnlyList<SecTicker>>(Tickers);
    }

    public Task<SecSubmission?> GetSubmissionAsync(string cik, CancellationToken cancellationToken)
    {
        Calls.Add($"submissions:{cik}");

        return Task.FromResult(Submissions.GetValueOrDefault(cik));
    }

    public Task<CompanyFacts?> GetCompanyFactsAsync(string cik, ConceptMap map, CancellationToken cancellationToken)
    {
        Calls.Add($"facts:{cik}");

        return Task.FromResult(Facts.GetValueOrDefault(cik));
    }

    public Task<IReadOnlyList<SecIndexEntry>?> GetDailyIndexAsync(DateOnly day, CancellationToken cancellationToken)
    {
        Calls.Add($"index:{day:yyyy-MM-dd}");

        return Task.FromResult<IReadOnlyList<SecIndexEntry>?>(Index.TryGetValue(day, out var entries) ? entries : null);
    }

    public Task<string?> GetFilingDocumentAsync(string cik, string accession, string primaryDocument, CancellationToken cancellationToken)
    {
        Calls.Add($"document:{accession}");

        return Task.FromResult(Documents.GetValueOrDefault(accession));
    }

    public async Task<bool> ReadBulkCompanyFactsAsync(ConceptMap map, Func<string, bool> wanted, Func<string, CompanyFacts, Task<bool>> handler, CancellationToken cancellationToken)
    {
        Calls.Add("bulk");
        foreach (var (cik, facts) in Facts.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (!wanted(cik))
            {
                continue;
            }

            OnBulkEntry?.Invoke(cik);
            if (!await handler(cik, facts))
            {
                return false;
            }
        }

        return true;
    }
}
