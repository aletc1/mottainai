namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

/// <summary>Finds <c>tests/fixtures/enablebanking</c> from the test binaries.</summary>
internal static class FixturePaths
{
    public static string Folder(params string[] parts)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine([directory.FullName, "tests", "fixtures", "enablebanking", .. parts]);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException($"tests/fixtures/enablebanking/{string.Join('/', parts)} not found above the test binaries.");
    }

    public static byte[] Read(string bankFolder, params string[] relative) => File.ReadAllBytes(Path.Combine([Folder(bankFolder), .. relative]));

    public static IEnumerable<string> TransactionPages(string bankFolder, string account) =>
        Directory.GetFiles(Path.Combine(Folder(bankFolder), account), "transactions-page-*.json").Order(StringComparer.Ordinal);
}
