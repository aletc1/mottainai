namespace Mottainai.Web.Domain.Market;

/// <summary>An ECB euro reference rate: units of a currency per 1 EUR on a day.</summary>
public sealed class FxRate
{
    public DateOnly RateDate { get; set; }

    public required string Currency { get; set; }

    public decimal EurRate { get; set; }

    public required string Source { get; set; }
}
