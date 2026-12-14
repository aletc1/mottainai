namespace Mottainai.Web.Domain.Market;

/// <summary>
/// An instrument's sector and industry in the application's own taxonomy (global reference data: ADR 0017), with where they came from. The industry is null when only the sector is known.
/// A row whose origin is <see cref="ClassificationOrigin.Manual"/> is never replaced by an automatic pass; removing it lets the automatic one classify again.
/// </summary>
public sealed class InstrumentClassification
{
    public Guid InstrumentId { get; set; }

    public required string SectorKey { get; set; }

    public string? IndustryKey { get; set; }

    public ClassificationOrigin Origin { get; set; }

    /// <summary>The source's own labels ("Industrials / Specialty Industrial Machinery"), kept so a mapping can be checked and re-run without asking the source again.</summary>
    public string? SourceLabel { get; set; }

    public DateTimeOffset ClassifiedAt { get; set; }
}
