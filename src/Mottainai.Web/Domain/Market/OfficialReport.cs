namespace Mottainai.Web.Domain.Market;

/// <summary>
/// One annual report a European register lists for a company (INV-5 part B, filings.xbrl.org): what the index said (when it was added, when it was published if it says), where its
/// xBRL-JSON lives and whether the job has read it. The index is walked once and kept here so a night can read the reports it has time for and the next night the others. Global reference data.
/// </summary>
public sealed class OfficialReport
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid CompanyId { get; set; }

    /// <summary>The register's own number for the report (a filings.xbrl.org id), unique.</summary>
    public required string ReportId { get; set; }

    public DateOnly PeriodEnd { get; set; }

    /// <summary>When the register added it: always present, and the conservative "known on" date when <see cref="PublishedAt"/> is missing.</summary>
    public DateTimeOffset AddedAt { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>Relative to the register's host.</summary>
    public string? JsonUrl { get; set; }

    public string? ReportUrl { get; set; }

    /// <summary>Null until the report was read; set once its figures were stored.</summary>
    public DateTimeOffset? ReadAt { get; set; }

    public int Attempts { get; set; }

    public string? LastErrorCode { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
