using System.Text.Json.Nodes;

namespace Mottainai.SpikeTools;

/// <summary>Reads the raw dumps the Web spike wrote. Only the tools read them; nothing here prints raw values.</summary>
public static class DumpReader
{
    public static IReadOnlyList<SessionDump> ReadAll(string dataPath)
    {
        var dumps = new List<SessionDump>();
        if (!Directory.Exists(dataPath))
        {
            return dumps;
        }

        foreach (var sessionFile in Directory.EnumerateFiles(dataPath, "session.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var sessionFolder = Path.GetDirectoryName(sessionFile)!;
            var relative = Path.GetRelativePath(dataPath, sessionFolder).Split(Path.DirectorySeparatorChar);
            var latest = Directory.GetDirectories(sessionFolder, "dump-*").Order(StringComparer.Ordinal).LastOrDefault();
            if (relative.Length == 3 && latest is not null)
            {
                dumps.Add(Read(relative[0], relative[1], sessionFolder, latest, sessionFile));
            }
        }

        return dumps;
    }

    private static SessionDump Read(string app, string bank, string sessionFolder, string dumpFolder, string sessionFile)
    {
        var accounts = Directory.GetDirectories(dumpFolder, "acc*").Order(StringComparer.Ordinal).Select(ReadAccount).ToList();
        var manifestFile = Path.Combine(dumpFolder, "manifest.json");
        var manifest = File.Exists(manifestFile) ? JsonNode.Parse(File.ReadAllText(manifestFile))!.AsArray() : [];

        return new SessionDump(app, bank, sessionFolder, dumpFolder, JsonNode.Parse(File.ReadAllText(sessionFile))!, accounts, manifest);
    }

    private static AccountDump ReadAccount(string directory)
    {
        var main = new List<JsonNode>();
        var pending = new List<JsonNode>();
        var mainPages = 0;
        var pendingPages = 0;

        foreach (var file in Directory.GetFiles(directory, "transactions-*-page-*.json").Order(StringComparer.Ordinal))
        {
            var isPending = Path.GetFileName(file).StartsWith("transactions-pdng-", StringComparison.Ordinal);
            var page = JsonNode.Parse(File.ReadAllText(file));
            var target = isPending ? pending : main;
            foreach (var transaction in page?["transactions"]?.AsArray() ?? [])
            {
                if (transaction is not null)
                {
                    target.Add(transaction.DeepClone());
                }
            }

            if (isPending)
            {
                pendingPages++;
            }
            else
            {
                mainPages++;
            }
        }

        return new AccountDump(
            Path.GetFileName(directory), ReadJson(directory, "details.json"), ReadJson(directory, "balances.json"), main, pending, mainPages, pendingPages);
    }

    private static JsonNode? ReadJson(string directory, string name)
    {
        var path = Path.Combine(directory, name);

        return File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) : null;
    }
}
