namespace Mottainai.UnitTests.Infrastructure.Market.Sec;

/// <summary>Finds <c>tests/fixtures/fundamentals/sec</c> from the test binaries. Everything there is invented, shaped like the SEC's payloads.</summary>
internal static class SecFixtures
{
    public static byte[] Bytes(string file)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            // The argument is a literal of the tests themselves, never user input.
            var candidate = Path.Combine(directory.FullName, "tests", "fixtures", "fundamentals", "sec", file);
            if (File.Exists(candidate))
            {
                return File.ReadAllBytes(candidate);  // nosemgrep: csharp.lang.security.filesystem.unsafe-path-combine.unsafe-path-combine
            }
        }

        throw new FileNotFoundException($"tests/fixtures/fundamentals/sec/{file} not found above the test binaries.");
    }
}
