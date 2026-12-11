using System.Text.Json.Nodes;

namespace Mottainai.SpikeTools;

/// <summary>Command-line entry points. Output is aggregated or counts only; nothing prints raw bank data.</summary>
public static class Commands
{
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Commands: analyse | anonymise | check-fixtures");

            return 2;
        }

        var repository = FindRepositoryRoot();
        var data = Option(args, "--data") ?? Path.Combine(repository, ".spike-data");

        return args[0] switch
        {
            "analyse" => Analyse(data),
            "anonymise" => Anonymise(args, data, repository),
            "check-fixtures" => CheckFixtures(args, data, repository),
            _ => Unknown(args[0]),
        };
    }

    private static int Analyse(string data)
    {
        var dumps = DumpReader.ReadAll(data);
        var terms = PrivateTerms.Load(data).With(HolderNames(dumps));
        Console.Write(Analyser.Report(dumps, terms));

        return 0;
    }

    private static int Anonymise(string[] args, string data, string repository)
    {
        var from = Option(args, "--from");
        var output = Option(args, "--out");
        if (from is null || output is null)
        {
            Console.Error.WriteLine("anonymise needs --from <session folder> and --out <fixtures folder>");

            return 2;
        }

        var dumps = DumpReader.ReadAll(data);
        var dump = dumps.FirstOrDefault(d => string.Equals(Path.GetFullPath(d.SessionFolder), Path.GetFullPath(from), StringComparison.Ordinal));
        if (dump is null)
        {
            Console.Error.WriteLine("No dump found in that session folder.");

            return 2;
        }

        var terms = PrivateTerms.Load(data).With(HolderNames(dumps));
        var outDirectory = Path.GetFullPath(output);
        if (!outDirectory.StartsWith(Path.Combine(repository, "tests", "fixtures"), StringComparison.Ordinal))
        {
            Console.Error.WriteLine("--out must be under tests/fixtures.");

            return 2;
        }

        if (Directory.Exists(outDirectory))
        {
            Directory.Delete(outDirectory, recursive: true);
        }

        var anonymiser = new Anonymiser(terms, Analyser.OwnIbans(dumps));
        anonymiser.Write(dump, outDirectory);

        // Besides the known real ids and names, no counterparty name the anonymiser replaced may survive anywhere.
        var forbidden = KnownRealValues(dumps, terms);
        forbidden.UnionWith(anonymiser.MaskedNames);
        var findings = FixtureScanner.Scan(outDirectory, forbidden);
        Print(findings);
        Console.WriteLine(findings.Count == 0 ? $"Fixtures written to {Path.GetRelativePath(repository, outDirectory)}. Self-check passed." : "Self-check FAILED: delete the output and fix the anonymiser.");

        return findings.Count == 0 ? 0 : 1;
    }

    private static int CheckFixtures(string[] args, string data, string repository)
    {
        var directory = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal)) ?? Path.Combine(repository, "tests", "fixtures");
        if (!Directory.Exists(directory))
        {
            Console.WriteLine("No fixtures folder: nothing to check.");

            return 0;
        }

        // With the raw dumps present the check is stricter: any real value taken from them is a leak.
        var dumps = DumpReader.ReadAll(data);
        var forbidden = dumps.Count == 0 ? [] : KnownRealValues(dumps, PrivateTerms.Load(data).With(HolderNames(dumps)));
        var findings = FixtureScanner.Scan(directory, forbidden);
        Print(findings);
        Console.WriteLine(findings.Count == 0 ? "Fixtures look safe." : $"{findings.Count} problem(s): fixtures are NOT safe to commit.");

        return findings.Count == 0 ? 0 : 1;
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"Unknown command '{command}'.");

        return 2;
    }

    private static void Print(IReadOnlyList<ScanFinding> findings)
    {
        foreach (var finding in findings)
        {
            Console.WriteLine($"  {finding.Rule} x{finding.Count} in {finding.File}");
        }
    }

    /// <summary>Real values that must never reach a fixture: IBANs, identifiers and names found in the raw dumps.</summary>
    private static HashSet<string> KnownRealValues(IReadOnlyList<SessionDump> dumps, PrivateTerms terms)
    {
        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (var iban in Analyser.OwnIbans(dumps))
        {
            values.Add(iban);
        }

        foreach (var dump in dumps)
        {
            Collect(dump.Session, values);
            foreach (var account in dump.Accounts)
            {
                Collect(account.Details, values);
            }
        }

        foreach (var name in terms.OwnNames)
        {
            values.Add(name);
        }

        return values;
    }

    private static void Collect(JsonNode? node, HashSet<string> values)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var property in obj)
                {
                    if (property.Key is "uid" or "session_id" or "identification_hash" or "identification" or "iban" && property.Value is JsonValue { } value && value.TryGetValue<string>(out var text))
                    {
                        values.Add(text);
                    }

                    Collect(property.Value, values);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    Collect(item, values);
                }

                break;
        }
    }

    private static IEnumerable<string> HolderNames(IReadOnlyList<SessionDump> dumps) =>
        dumps.SelectMany(d => d.Accounts).Select(a => (string?)a.Details?["name"]).OfType<string>();

    private static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);

        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Mottainai.slnx")))
            {
                return directory.FullName;
            }
        }

        return Directory.GetCurrentDirectory();
    }
}
