using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "lei": (1) how many of the sampled stocks of each home market have an issuer LEI in GLEIF's ISIN-LEI file (the base of the share-class grouping), and (2) the depositary
/// receipt trap: does an ADR or GDR ISIN map to the issuer's LEI or to the depositary bank's? If it maps to the bank, unrelated companies would collapse into one "company".
/// </summary>
internal static partial class LeiProbe
{
    private static readonly string[] BankWords = ["BANK", "TRUST", "CITI", "MORGAN", "MELLON", "DEPOSITARY", "DEUTSCHE", "HSBC", "STATE STREET"];

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var results = StockResult.Read();
        var catalogue = await StockCatalogue.LoadAsync(services, cancellationToken);
        var receipts = catalogue.Where(c => ReceiptName().IsMatch(c.Name) && c.Isin.StartsWith("US", StringComparison.Ordinal)).ToList();
        var receiptSample = Sampling.Draw(receipts, 30, r => r.Isin);
        var wanted = catalogue.Select(r => r.Isin).Concat(receiptSample.Select(r => r.Isin)).ToHashSet(StringComparer.Ordinal);

        using var gleif = new SourceClient("gleif", "Mottainai-market/1.0 (private family finance app)", 1);
        var latest = await gleif.GetTextAsync("https://mapping.gleif.org/api/v2/isin-lei/latest", "isin-lei-latest.json", true, cancellationToken);
        if (latest is null)
        {
            Console.WriteLine("GLEIF ISIN-LEI file: the 'latest' record is not available: NOT MEASURED");

            return 1;
        }

        using var meta = JsonDocument.Parse(latest);
        var attributes = meta.RootElement.GetProperty("data").GetProperty("attributes");
        var download = await gleif.GetAsync(attributes.GetProperty("downloadLink").GetString()!, attributes.GetProperty("fileName").GetString()!, false, cancellationToken);
        if (!download.Ok)
        {
            Console.WriteLine($"GLEIF ISIN-LEI file: download failed (HTTP {download.Status}): NOT MEASURED");

            return 1;
        }

        var isinToLei = new Dictionary<string, string>(StringComparer.Ordinal);
        var leiCount = new Dictionary<string, int>(StringComparer.Ordinal);
        long rows = 0;
        for (var pass = 0; pass < 2; pass++)
        {
            using var archive = ZipFile.OpenRead(download.Path);
            foreach (var entry in archive.Entries.Where(e => e.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)))
            {
                using var reader = new StreamReader(entry.Open());
                _ = await reader.ReadLineAsync(cancellationToken);
                while (await reader.ReadLineAsync(cancellationToken) is { } line)
                {
                    var comma = line.IndexOf(',', StringComparison.Ordinal);
                    if (comma < 0)
                    {
                        continue;
                    }

                    var lei = line[..comma].Trim('"');
                    var isin = line[(comma + 1)..].Trim('"');
                    if (pass == 0)
                    {
                        rows++;
                        if (wanted.Contains(isin))
                        {
                            isinToLei[isin] = lei;
                        }
                    }
                    else if (leiCount.TryGetValue(lei, out var n))
                    {
                        leiCount[lei] = n + 1;
                    }
                }
            }

            if (pass == 0)
            {
                foreach (var lei in isinToLei.Values.Distinct())
                {
                    leiCount[lei] = 0;
                }
            }
        }

        Console.WriteLine($"== GLEIF ISIN-LEI file: {rows:N0} pairs; peak working set {PeakMemory.Mebibytes} MiB");
        Console.WriteLine("\nISIN with a LEI in the file, per home market (a census of every common stock of the catalogue):");
        foreach (var group in HomeMics.Groups)
        {
            var rowsOfGroup = catalogue.Where(r => r.Group == group).ToList();
            if (rowsOfGroup.Count > 0)
            {
                Console.WriteLine($"   {group,-12} {100.0 * rowsOfGroup.Count(r => isinToLei.ContainsKey(r.Isin)) / rowsOfGroup.Count,5:0}%  (of {rowsOfGroup.Count:N0})");
            }
        }

        var sharedAll = catalogue.Where(r => isinToLei.ContainsKey(r.Isin)).GroupBy(r => isinToLei[r.Isin]).Count(g => g.Count() > 1);
        Console.WriteLine($"catalogue stocks: {catalogue.Count:N0}; with a LEI {catalogue.Count(r => isinToLei.ContainsKey(r.Isin)):N0}; LEIs shared by two or more catalogue ISINs (share classes and dual lines): {sharedAll:N0}");

        foreach (var result in results)
        {
            result.Lei = isinToLei.GetValueOrDefault(result.Isin);
        }

        StockResult.Write(results);

        await ReceiptsAsync(gleif, receiptSample, isinToLei, leiCount, cancellationToken);

        return 0;
    }

    private static async Task ReceiptsAsync(SourceClient gleif, List<StockRow> receipts, Dictionary<string, string> isinToLei, Dictionary<string, int> leiCount, CancellationToken cancellationToken)
    {
        Console.WriteLine($"\n== Depositary receipts: {receipts.Count} US ISINs whose catalogue name says ADR/ADS/GDR/SPON (a seeded draw)");
        var found = receipts.Where(r => isinToLei.ContainsKey(r.Isin)).ToList();
        Console.WriteLine($"   with a LEI in the file: {found.Count}/{receipts.Count}");
        var bankLike = 0;
        var checkedNames = 0;
        var manyIsins = 0;
        foreach (var receipt in found)
        {
            var lei = isinToLei[receipt.Isin];
            if (leiCount.GetValueOrDefault(lei) > 100)
            {
                manyIsins++;
            }

            var json = await gleif.GetTextAsync($"https://api.gleif.org/api/v1/lei-records/{lei}", $"lei/{lei}.json", false, cancellationToken);
            if (json is null)
            {
                continue;
            }

            checkedNames++;
            using var document = JsonDocument.Parse(json);
            var legalName = document.RootElement.GetProperty("data").GetProperty("attributes").GetProperty("entity").GetProperty("legalName").GetProperty("name").GetString() ?? string.Empty;
            var firstWord = Regex.Match(receipt.Name, "[A-Za-z]{4,}").Value;
            var overlaps = firstWord.Length > 0 && legalName.Contains(firstWord, StringComparison.OrdinalIgnoreCase);
            if (!overlaps && BankWords.Any(w => legalName.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                bankLike++;
            }
        }

        Console.WriteLine($"   legal names read through GLEIF's API: {checkedNames}; LEI of a bank-like entity whose name does not match the company: {bankLike}; LEI carrying more than 100 ISINs: {manyIsins}");
        Console.WriteLine(bankLike > 0 || manyIsins > 0
            ? "   => depositary receipts can map to the depositary's LEI: grouping must leave them out (or use the underlying issuer)."
            : "   => no sign of the trap in this sample: the receipts map to the issuer's own LEI.");
    }

    [GeneratedRegex(@"\b(ADR|ADS|GDR|SPON|SPONS)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReceiptName();
}
