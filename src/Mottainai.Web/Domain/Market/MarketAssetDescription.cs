namespace Mottainai.Web.Domain.Market;

/// <summary>The "About" text of an instrument. Wikipedia text is CC BY-SA: its page and licence travel with it.</summary>
public sealed class MarketAssetDescription
{
    public Guid InstrumentId { get; set; }

    public required string Language { get; set; }

    public required string Title { get; set; }

    public required string Text { get; set; }

    public required string SourceUrl { get; set; }

    public string? WikidataId { get; set; }

    public required string Licence { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}
