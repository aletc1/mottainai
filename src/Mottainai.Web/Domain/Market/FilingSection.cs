namespace Mottainai.Web.Domain.Market;

/// <summary>One section of a stored filing, in document order (INV-5): a 10-K Item, or (ESEF) a chunk or a named note.</summary>
public sealed class FilingSection
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid FilingId { get; set; }

    /// <summary>A stable name: <c>item-1</c>, <c>item-1a</c>, <c>item-7</c>.</summary>
    public required string Key { get; set; }

    public int Ordinal { get; set; }

    public required string Heading { get; set; }

    public required string Text { get; set; }

    public int EstimatedTokens { get; set; }
}
