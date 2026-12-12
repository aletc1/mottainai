namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Mapping;

/// <summary>
/// A plain-text snapshot kept in the repository under <c>Snapshots/</c>. A difference fails the test; run with <c>UPDATE_SNAPSHOTS=1</c> to rewrite the file, then
/// review the diff like any other change. (Verify needs a sponsorship licence decision that is not ours to take, so this is the small part of it we use.)
/// </summary>
internal static class Snapshot
{
    public static void Assert(string name, string actual)
    {
        var path = Path.Combine(SnapshotsFolder(), $"{name}.verified.txt");
        actual = actual.ReplaceLineEndings("\n").TrimEnd() + "\n";

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            File.WriteAllText(path, actual);

            return;
        }

        if (!File.Exists(path))
        {
            throw new Xunit.Sdk.XunitException($"Snapshot {name} does not exist. Run the tests with UPDATE_SNAPSHOTS=1 to create it, and review it.");
        }

        var expected = File.ReadAllText(path).ReplaceLineEndings("\n");
        if (expected != actual)
        {
            throw new Xunit.Sdk.XunitException($"Snapshot {name} differs. If the change is intended, run the tests with UPDATE_SNAPSHOTS=1 and review the diff of {path}.");
        }
    }

    private static string SnapshotsFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "tests", "Mottainai.UnitTests", "Infrastructure", "EnableBanking", "Mapping", "Snapshots");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("The Snapshots folder was not found above the test binaries.");
    }
}
