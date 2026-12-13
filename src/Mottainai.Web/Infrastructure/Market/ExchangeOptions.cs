namespace Mottainai.Web.Infrastructure.Market;

/// <summary>An override of a venue's trading hours under <c>Market:Exchanges:{Venue}</c>. Anything left unset keeps the default of <see cref="Mottainai.Web.Application.Market.ExchangeSchedules"/>.</summary>
public sealed class ExchangeOptions
{
    public string? TimeZone { get; set; }

    /// <summary>Local opening time, HH:mm.</summary>
    public string? Open { get; set; }

    /// <summary>Local closing time, HH:mm. Earlier than the open means the session runs through midnight.</summary>
    public string? Close { get; set; }

    public bool? AllDay { get; set; }
}
