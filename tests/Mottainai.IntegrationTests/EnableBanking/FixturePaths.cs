namespace Mottainai.IntegrationTests.EnableBanking;

/// <summary>Finds <c>tests/fixtures/enablebanking</c> from the test binaries.</summary>
internal static class FixturePaths
{
    public static string Read(params string[] relative)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine([directory.FullName, "tests", "fixtures", "enablebanking", .. relative]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }
        }

        throw new FileNotFoundException($"tests/fixtures/enablebanking/{string.Join('/', relative)} not found above the test binaries.");
    }

    /// <summary>The captured pages of the Mock ASPSP account, in order.</summary>
    public static IReadOnlyList<string> MockAspspPages() =>
        Enumerable.Range(1, 6).Select(n => Read("mock-aspsp", "acc01", $"transactions-page-{n:000}.json")).ToList();
}
