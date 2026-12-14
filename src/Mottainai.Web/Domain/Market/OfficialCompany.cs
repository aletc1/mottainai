namespace Mottainai.Web.Domain.Market;

/// <summary>
/// A company as an official source states it (INV-5; global reference data, ADR 0017): the SEC by CIK, ESEF by LEI. Its accounts are <see cref="MarketFundamentalYear"/> rows keyed by this company, not
/// by an instrument, so a company with no instrument is stored (and counted in <c>/admin</c>) without being ranked, and two share classes of one company share one set of accounts.
/// </summary>
public sealed class OfficialCompany
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary><c>sec</c> or <c>esef</c> (<c>MarketSources</c>).</summary>
    public required string Source { get; set; }

    /// <summary>The ten-digit CIK, or the twenty-character LEI.</summary>
    public required string Identifier { get; set; }

    public required string Name { get; set; }

    public string? Country { get; set; }

    public HomeRegion? Region { get; set; }

    /// <summary>The SEC's four-digit industry code, as text so a leading zero is kept.</summary>
    public string? Sic { get; set; }

    public string? EntityType { get; set; }

    /// <summary>The tickers the company lists, normalised (<c>BRK-B</c>), for linking to instruments.</summary>
    public string[] Tickers { get; set; } = [];

    public string? Exchange { get; set; }

    public string? LastAnnualForm { get; set; }

    public DateOnly? LastAnnualFiledOn { get; set; }

    /// <summary>An operating company with an annual report in the last 18 months and a common listing: the universe the facts are read for.</summary>
    public bool InUniverse { get; set; }

    /// <summary>The company reports IFRS inside the SEC data (a 20-F filer): stored and counted until the IFRS map reads it.</summary>
    public bool PendingIfrsMap { get; set; }

    /// <summary>The company's size when nothing prices it: the public float, else the revenue, said in <see cref="SizeBasis"/>. Never called a market cap.</summary>
    public decimal? SizeValue { get; set; }

    public string? SizeBasis { get; set; }

    public string? SizeCurrency { get; set; }

    public decimal? SizeEur { get; set; }

    /// <summary>The last time the company's own record (SIC, forms, tickers) was read.</summary>
    public DateTimeOffset? ProfileAt { get; set; }

    /// <summary>The latest <c>filed</c> date among the facts stored, so a weekly pass resumes where the last one stopped.</summary>
    public DateOnly? FactsFiledThrough { get; set; }

    public DateTimeOffset? FactsFetchedAt { get; set; }

    public DateTimeOffset? LastAttemptAt { get; set; }

    public string? LastErrorCode { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
