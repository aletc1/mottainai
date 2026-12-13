namespace Mottainai.MarketTools.Fundamentals;

/// <summary>One listed SEC registrant, as the universe step keeps it (local only: it holds company names and tickers).</summary>
internal sealed class SecCompany
{
    public long Cik { get; set; }

    public string Name { get; set; } = string.Empty;

    public List<string> Tickers { get; set; } = [];

    public string Exchange { get; set; } = string.Empty;

    public string? Sic { get; set; }

    public string? EntityType { get; set; }

    /// <summary>Annual-report forms (10-K, 20-F, 40-F and their variants) with their filing and period dates, newest first, from the recent-filings block of <c>submissions</c>.</summary>
    public List<SecAnnualFiling> AnnualFilings { get; set; } = [];

    /// <summary>Forms of funds seen in the recent filings (N-CSR, N-PORT, 497, 485BPOS…).</summary>
    public bool FundForms { get; set; }

    public bool HasRecentAnnual { get; set; }

    public string? PrimaryDocument { get; set; }

    public string? PrimaryAccession { get; set; }

    public string? PrimaryForm { get; set; }
}

internal sealed record SecAnnualFiling(string Form, string Filed, string? Period);
