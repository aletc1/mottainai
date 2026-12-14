namespace Mottainai.Web.Domain.Market;

/// <summary>An annual filing whose text is stored for Claude (INV-5): the latest two per company. Global reference data; the text is third-party and is always served as untrusted.</summary>
public sealed class OfficialFiling
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid CompanyId { get; set; }

    public required string Accession { get; set; }

    public required string Form { get; set; }

    public DateOnly FiledOn { get; set; }

    public DateOnly PeriodEnd { get; set; }

    /// <summary>The link to the original document at the source.</summary>
    public required string DocumentUrl { get; set; }

    public string? Language { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
