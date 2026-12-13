namespace Mottainai.Web.Domain.Market;

/// <summary>A company profile from one source (sector, industry, country, logo, website).</summary>
public sealed class MarketCompanyProfile
{
    public Guid InstrumentId { get; set; }

    public required string Source { get; set; }

    public string? Sector { get; set; }

    public string? Industry { get; set; }

    public string? Country { get; set; }

    public string? LogoUrl { get; set; }

    public string? Website { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
