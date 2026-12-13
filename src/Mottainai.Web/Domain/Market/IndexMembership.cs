namespace Mottainai.Web.Domain.Market;

/// <summary>An instrument's membership of an index (IBEX 35, EURO STOXX 50…).</summary>
public sealed class IndexMembership
{
    public Guid InstrumentId { get; set; }

    public required string IndexKey { get; set; }

    public required string Source { get; set; }

    public DateTimeOffset AsOf { get; set; }
}
