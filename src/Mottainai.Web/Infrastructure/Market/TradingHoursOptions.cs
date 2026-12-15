namespace Mottainai.Web.Infrastructure.Market;

/// <summary>An override or an addition of a market's trading hours under <c>Market:TradingHours:{MIC}</c>. Anything left unset keeps the default of <see cref="Mottainai.Web.Application.Market.TradingHours"/>.</summary>
public sealed class TradingHoursOptions
{
    public string? TimeZone { get; set; }

    /// <summary>Local opening time, HH:mm.</summary>
    public string? Open { get; set; }

    /// <summary>Local closing time, HH:mm.</summary>
    public string? Close { get; set; }

    /// <summary>The lunch break, when the market has one (Tokyo, Hong Kong, Singapore, Shanghai).</summary>
    public string? BreakStart { get; set; }

    public string? BreakEnd { get; set; }
}
