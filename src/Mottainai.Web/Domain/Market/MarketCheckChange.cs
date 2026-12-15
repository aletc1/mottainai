namespace Mottainai.Web.Domain.Market;

/// <summary>A change of level of one check of one stock (global reference data: ADR 0017), so a later session can say "this alert appeared on…". The first computation has no previous level. Append-only.</summary>
public sealed class MarketCheckChange
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid InstrumentId { get; set; }

    public required string CheckKey { get; set; }

    public DateTimeOffset At { get; set; }

    public Guid? RunId { get; set; }

    public string? FromLevel { get; set; }

    public required string ToLevel { get; set; }

    public decimal? Value { get; set; }
}
