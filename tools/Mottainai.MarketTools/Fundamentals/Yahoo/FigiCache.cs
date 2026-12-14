using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>OpenFIGI's listings of the ISINs the probe needs, read through the application's own client and kept on disk (the pace is 20 calls a minute, ten ISINs a call).</summary>
internal sealed class FigiCache
{
    private readonly string _path = Path.Combine(ToolHost.DataFolder(), "yahoo-fundamentals", "figi.json");
    private readonly Dictionary<string, List<Listing>> _cache;

    public FigiCache()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        _cache = File.Exists(_path) ? JsonSerializer.Deserialize<Dictionary<string, List<Listing>>>(File.ReadAllText(_path)) ?? [] : [];
    }

    public sealed record Listing(string? Ticker, string? ExchCode, string? SecurityType, string? Name);

    public IReadOnlyList<Listing> Of(string isin) => _cache.GetValueOrDefault(isin) ?? [];

    public bool Has(string isin) => _cache.ContainsKey(isin);

    public async Task ResolveAsync(IServiceProvider services, IEnumerable<string> isins, CancellationToken cancellationToken)
    {
        var missing = isins.Distinct(StringComparer.Ordinal).Where(i => !_cache.ContainsKey(i)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        Console.WriteLine($"OpenFIGI: {missing.Count} ISINs to resolve (about {missing.Count / 10 / 20 + 1} min at its own pace)");
        var resolver = services.GetRequiredService<ISymbolResolver>();
        for (var offset = 0; offset < missing.Count; offset += 100)
        {
            var chunk = missing.Skip(offset).Take(100).ToList();
            try
            {
                var result = await resolver.ResolveIsinsAsync(chunk, cancellationToken);
                for (var i = 0; i < chunk.Count; i++)
                {
                    _cache[chunk[i]] = [.. result[i].Select(l => new Listing(l.Ticker, l.ExchCode, l.SecurityType, l.Name))];
                }
            }
            catch (MarketSourceException ex)
            {
                Console.WriteLine($"  OpenFIGI failed at {offset}: {ex.Code}; the rest stays unresolved (run again to continue)");
                break;
            }

            File.WriteAllText(_path, JsonSerializer.Serialize(_cache));
            Console.WriteLine($"  resolved {Math.Min(offset + 100, missing.Count)}/{missing.Count}");
        }
    }

    /// <summary>The home listing of a stock: the one on an exchange code of its home market. <c>Why</c> says what went wrong when there is none.</summary>
    public (string? Symbol, string? SecurityType, string Why) HomeListing(StockRow row)
    {
        if (HomeMics.Info(row.Mic) is not { } info)
        {
            return (null, null, "no-mapping");
        }

        var listing = Of(row.Isin).Where(l => l.Ticker is not null && l.ExchCode is not null && info.ExchCodes.Contains(l.ExchCode, StringComparer.OrdinalIgnoreCase))
            .OrderBy(l => Array.IndexOf(info.ExchCodes, l.ExchCode)).FirstOrDefault();

        return listing is null ? (null, null, Has(row.Isin) ? "no-home-listing" : "figi-missing") : (HomeMics.Symbol(listing.Ticker!, row.Mic!), listing.SecurityType, "ok");
    }
}
