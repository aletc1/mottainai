using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;

namespace Mottainai.IntegrationTests.Market;

/// <summary>An in-memory European register: the reports a test lists in its index, the years each one states, and a log of what was asked. Everything in it is invented.</summary>
internal sealed class FakeEsef : IEuropeanFilingsSource
{
    public sealed record Year(int FiscalYear, decimal Revenue, decimal NetIncome, decimal Assets);

    public sealed record Spec(Year[] Years, Dictionary<string, string>? Notes = null);

    public List<EsefIndexEntry> Index { get; } = [];

    public Dictionary<string, Spec> Reports { get; } = new(StringComparer.Ordinal);

    public List<string> Calls { get; } = [];

    /// <summary>Called with the report id before each report is read (a test moves the clock or fails a read here).</summary>
    public Action<string>? OnRead { get; set; }

    public string? FailIndexWith { get; set; }

    /// <summary>Report id → the code its read fails with.</summary>
    public Dictionary<string, string> FailReports { get; } = new(StringComparer.Ordinal);

    public Task<EsefIndexPage> GetIndexAsync(DateTimeOffset? since, int pageSize, int pageNumber, CancellationToken cancellationToken)
    {
        Calls.Add("index");
        if (FailIndexWith is { } code)
        {
            throw new MarketSourceException("xbrl-org", code);
        }

        var page = Index.Where(e => since is null || e.AddedAt >= since).OrderBy(e => e.AddedAt).ThenBy(e => e.ReportId, StringComparer.Ordinal).Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();

        return Task.FromResult(new EsefIndexPage(page, Index.Count));
    }

    public Task<EsefReportRead?> ReadReportAsync(string jsonUrl, ConceptMap map, EsefReportRef report, bool withNotes, CancellationToken cancellationToken)
    {
        Calls.Add($"report:{report.ReportId}:{(withNotes ? "notes" : "figures")}");
        OnRead?.Invoke(report.ReportId);
        if (FailReports.TryGetValue(report.ReportId, out var failure))
        {
            throw new MarketSourceException("xbrl-org", failure);
        }

        if (!Reports.TryGetValue(report.ReportId, out var spec))
        {
            return Task.FromResult<EsefReportRead?>(null);
        }

        var facts = new Dictionary<string, List<OfficialFact>>(StringComparer.Ordinal);

        void Add(string concept, OfficialFact fact)
        {
            if (!facts.TryGetValue(concept, out var list))
            {
                facts[concept] = list = [];
            }

            list.Add(fact);
        }

        foreach (var year in spec.Years)
        {
            var end = new DateOnly(year.FiscalYear, 12, 31);
            Add("ifrs-full:Revenue", new OfficialFact(end.AddDays(-364), end, year.Revenue, "EUR", report.Accession, "ESEF", report.Filed, report.DateBasis));
            Add("ifrs-full:ProfitLoss", new OfficialFact(end.AddDays(-364), end, year.NetIncome, "EUR", report.Accession, "ESEF", report.Filed, report.DateBasis));
            Add("ifrs-full:Assets", new OfficialFact(null, end, year.Assets, "EUR", report.Accession, "ESEF", report.Filed, report.DateBasis));
        }

        var notes = withNotes && spec.Notes is not null
            ? spec.Notes.Select(n => new EsefTextBlock(n.Key, n.Value, new DateOnly(spec.Years.Max(y => y.FiscalYear), 12, 31))).ToList()
            : [];

        return Task.FromResult<EsefReportRead?>(new EsefReportRead(new CompanyFacts(facts.ToDictionary(f => f.Key, f => (IReadOnlyList<OfficialFact>)f.Value, StringComparer.Ordinal), false, true), notes, notes.Count > 0 ? "en" : null, facts.Sum(f => f.Value.Count)));
    }
}
