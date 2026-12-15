namespace Mottainai.Web.Domain.Market;

/// <summary>The risk-free reference a platform administrator sets (for example the 12-month Treasury bill yield), with its label and the date it is from (global reference data: ADR 0017). Append-only: the latest row is the current one and every run stores the one it used.</summary>
public sealed class MarketCheckReferenceRate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>A fraction: 0.025 is 2.5 %.</summary>
    public decimal Rate { get; set; }

    public required string Label { get; set; }

    public DateOnly AsOf { get; set; }

    public DateTimeOffset SetAt { get; set; }
}
