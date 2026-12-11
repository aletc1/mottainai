using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>Reads and writes <c>.spike-data/&lt;app&gt;/&lt;bank&gt;/&lt;timestamp&gt;/session.json</c>.</summary>
public sealed partial class SpikeSessionStore(IOptions<SpikeOptions> options)
{
    private const string SessionFileName = "session.json";

    private string Root => options.Value.DataPath ?? throw new InvalidOperationException("EnableBanking:Spike:DataPath was not resolved.");

    /// <summary>Saves the raw session answer first, before anything else can fail, and returns its folder.</summary>
    public async Task<string> SaveAsync(string app, string aspsp, byte[] sessionJson, CancellationToken ct)
    {
        // GetFileName keeps both names to a single path segment even if a caller passes something unexpected.
        var directory = Path.Combine(Root, Path.GetFileName(ToFolderName(app)), Path.GetFileName(ToFolderName(aspsp)), DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(Path.Combine(directory, SessionFileName), sessionJson, ct);

        return directory;
    }

    public IReadOnlyList<SpikeSessionEntry> List()
    {
        if (!Directory.Exists(Root))
        {
            return [];
        }

        var entries = new List<SpikeSessionEntry>();
        foreach (var file in Directory.EnumerateFiles(Root, SessionFileName, SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var directory = Path.GetDirectoryName(file)!;
            var relative = Path.GetRelativePath(Root, directory).Split(Path.DirectorySeparatorChar);
            if (relative.Length != 3)
            {
                continue;
            }

            var session = EnableBankingJson.Deserialize<SessionResponse>(File.ReadAllBytes(file));
            entries.Add(new SpikeSessionEntry(relative[0], relative[1], session.SessionId, directory, session.Accounts.Select(a => a.Uid).ToList()));
        }

        return entries;
    }

    /// <summary>Bank names become folder names; anything outside a safe set is replaced so a name cannot escape the root.</summary>
    public static string ToFolderName(string name) => UnsafeCharacters().Replace(name, "_");

    [GeneratedRegex("[^A-Za-z0-9._-]")]
    private static partial Regex UnsafeCharacters();
}
