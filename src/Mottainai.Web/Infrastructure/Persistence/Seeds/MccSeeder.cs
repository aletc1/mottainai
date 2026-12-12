using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Seeds;

/// <summary>
/// Makes <c>mcc_map</c> match <c>mcc.es.json</c> exactly: adds, updates and removes rows, so running it twice changes nothing. It runs in the
/// migrate step as the owner role; the application's role can only read the table.
/// </summary>
public static class MccSeeder
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<int> ApplyAsync(MottainaiDbContext db, CancellationToken cancellationToken = default)
    {
        var wanted = Load().ToDictionary(r => (r.MccFrom, r.MccTo));
        var existing = await db.MccMap.ToDictionaryAsync(r => (r.MccFrom, r.MccTo), cancellationToken);

        foreach (var (range, row) in existing)
        {
            if (!wanted.TryGetValue(range, out var desired))
            {
                db.MccMap.Remove(row);
            }
            else if (row.CategoryKey != desired.CategoryKey)
            {
                row.CategoryKey = desired.CategoryKey;
            }
        }

        db.MccMap.AddRange(wanted.Where(w => !existing.ContainsKey(w.Key)).Select(w => w.Value));
        await db.SaveChangesAsync(cancellationToken);

        return wanted.Count;
    }

    public static IReadOnlyList<MccRange> Load()
    {
        using var stream = typeof(MccSeeder).Assembly.GetManifestResourceStream("mcc.es.json")
            ?? throw new InvalidOperationException("The MCC map is not embedded.");
        var file = JsonSerializer.Deserialize<SeedFile>(stream, Json) ?? throw new InvalidOperationException("The MCC map is empty.");

        return file.Ranges.Select(r => new MccRange { MccFrom = r.From, MccTo = r.To, CategoryKey = r.Category }).ToList();
    }

    private sealed record SeedFile(IReadOnlyList<SeedRange> Ranges);

    private sealed record SeedRange(short From, short To, string Category);
}
