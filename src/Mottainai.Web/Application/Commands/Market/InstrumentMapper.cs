using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

internal static class InstrumentMapper
{
    public static string ClassName(AssetClass assetClass) => assetClass.ToString().ToLowerInvariant();

    public static InstrumentSummaryDto Summary(MarketInstrument i, string? logo = null) =>
        new(i.Key, i.Isin, i.Name, i.Subtitle, ClassName(i.AssetClass), i.EtpKind?.ToString().ToLowerInvariant(), i.DisplayTicker, i.Country, logo ?? i.LogoUrl, i.Derivatives);
}
