using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>The catalogue's common stocks as the application's own clients read them (Frankfurt with its home market, Xetra without). Counts are printed by the caller; nothing is written.</summary>
internal static class StockCatalogue
{
    public static async Task<List<StockRow>> LoadAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var frankfurt = await services.GetRequiredService<IFrankfurtInstrumentSource>().GetAllAsync(cancellationToken);
        var xetra = await services.GetRequiredService<IXetraInstrumentSource>().GetAllAsync(cancellationToken);
        var rows = new Dictionary<string, StockRow>(StringComparer.OrdinalIgnoreCase);
        var xetraIsins = xetra.Select(x => x.Isin).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var f in frankfurt.Where(i => i.InstrumentType == "CS"))
        {
            rows.TryAdd(f.Isin, new StockRow(f.Isin, f.Name, string.IsNullOrWhiteSpace(f.PrimaryMic) ? HomeMics.MicFromIsin(f.Isin) : f.PrimaryMic, string.IsNullOrWhiteSpace(f.PrimaryMic) ? "IsinPrefix" : "Frankfurt", true, xetraIsins.Contains(f.Isin)));
        }

        foreach (var x in xetra.Where(i => i.InstrumentType == "CS").Where(x => !rows.ContainsKey(x.Isin)))
        {
            rows.TryAdd(x.Isin, new StockRow(x.Isin, x.Name, HomeMics.MicFromIsin(x.Isin), "IsinPrefix", false, true));
        }

        return [.. rows.Values.OrderBy(r => r.Isin, StringComparer.Ordinal)];
    }
}
