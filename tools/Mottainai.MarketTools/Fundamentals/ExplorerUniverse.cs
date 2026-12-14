using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// The stocks the explorer has today: the Xetra common stocks (CS) plus the stocks of the curated seed. OpenFIGI gives each one's US listings (cached on disk after the first run: about 175
/// calls, ten ISINs per call, at its own pace), which is how a SEC company is linked to an explorer instrument.
/// </summary>
internal static class ExplorerUniverse
{
    private static readonly string[] UsExchangeCodes = ["US", "UN", "UW", "UQ", "UA", "UR", "UP", "UF", "UV", "UB"];

    public static async Task<IReadOnlyList<ExplorerStock>> LoadAsync(IServiceProvider services, bool resolve, CancellationToken cancellationToken)
    {
        var xetra = await XetraProbe.LoadAsync(null, cancellationToken);
        var stocks = xetra.Where(i => i.InstrumentType == "CS").DistinctBy(i => i.Isin).Select(i => (i.Isin, i.Name, i.Mnemonic)).ToList();
        foreach (var isin in SeedStockIsins().Where(s => stocks.All(x => x.Isin != s.Isin)))
        {
            stocks.Add((isin.Isin, isin.Name, string.Empty));
        }

        var listings = resolve ? await ResolveAsync(services, [.. stocks.Select(s => s.Isin)], cancellationToken) : [];

        return [.. stocks.Select(s => new ExplorerStock(
            s.Isin,
            s.Name,
            s.Mnemonic,
            s.Isin[..2],
            [.. (listings.GetValueOrDefault(s.Isin) ?? []).Where(l => l.ExchCode is { } e && UsExchangeCodes.Contains(e) && l.Ticker is not null).Select(l => l.Ticker!).Distinct()],
            listings.ContainsKey(s.Isin)))];
    }

    private static List<(string Isin, string Name)> SeedStockIsins()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(ToolHost.RepositoryRoot(), "src", "Mottainai.Web", "Infrastructure", "Market", "Seeds", "market-seed.json")));

        return [.. document.RootElement.GetProperty("order").EnumerateArray()
            .Where(o => o.TryGetProperty("name", out _) && o.GetProperty("key").GetString() is { Length: 12 } key && char.IsLetter(key[0]) && char.IsLetter(key[1]) && key.Any(char.IsDigit))
            .Select(o => (o.GetProperty("key").GetString()!, o.GetProperty("name").GetString()!))];
    }

    private sealed record Listing(string? Ticker, string? ExchCode, string? SecurityType);

    private static async Task<Dictionary<string, List<FigiListing>>> ResolveAsync(IServiceProvider services, IReadOnlyList<string> isins, CancellationToken cancellationToken)
    {
        var cachePath = Path.Combine(ToolHost.DataFolder(), "fundamentals", "openfigi-listings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
        var cache = File.Exists(cachePath)
            ? JsonSerializer.Deserialize<Dictionary<string, List<Listing>>>(File.ReadAllText(cachePath)) ?? []
            : [];
        var missing = isins.Where(i => !cache.ContainsKey(i)).ToList();
        if (missing.Count > 0)
        {
            Console.WriteLine($"OpenFIGI: {missing.Count} ISINs to resolve (cached: {cache.Count}); this runs at OpenFIGI's own pace, about {missing.Count / 10 / 20 + 1} min per 2,000.");
            var resolver = services.GetRequiredService<ISymbolResolver>();
            for (var offset = 0; offset < missing.Count; offset += 100)
            {
                var chunk = missing.Skip(offset).Take(100).ToList();
                try
                {
                    var result = await resolver.ResolveIsinsAsync(chunk, cancellationToken);
                    for (var i = 0; i < chunk.Count; i++)
                    {
                        cache[chunk[i]] = [.. result[i].Select(l => new Listing(l.Ticker, l.ExchCode, l.SecurityType))];
                    }
                }
                catch (MarketSourceException ex)
                {
                    Console.WriteLine($"  openfigi failed at {offset}: {ex.Code}; the rest stays unresolved (run again to continue)");
                    break;
                }

                File.WriteAllText(cachePath, JsonSerializer.Serialize(cache));
                Console.WriteLine($"  resolved {Math.Min(offset + 100, missing.Count)}/{missing.Count}");
            }
        }

        return cache.ToDictionary(c => c.Key, c => c.Value.Select(l => new FigiListing(string.Empty, null, l.Ticker, l.ExchCode, l.SecurityType, null)).ToList());
    }
}
