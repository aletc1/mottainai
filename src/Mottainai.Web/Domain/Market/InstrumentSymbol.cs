namespace Mottainai.Web.Domain.Market;

/// <summary>The symbol a provider knows an instrument by.</summary>
public sealed class InstrumentSymbol
{
    public Guid InstrumentId { get; set; }

    public required string Provider { get; set; }

    public required string Symbol { get; set; }

    public string? ExchangeCode { get; set; }

    public string? Currency { get; set; }

    public SymbolOrigin Origin { get; set; }

    public DateTimeOffset? VerifiedAt { get; set; }
}
