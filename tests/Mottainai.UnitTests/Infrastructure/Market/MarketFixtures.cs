using System.Text.Json;

namespace Mottainai.UnitTests.Infrastructure.Market;

/// <summary>Finds <c>tests/fixtures/market</c> from the test binaries. The fixtures are synthetic: shaped like the real payloads, never a copy of one (the repository is public).</summary>
internal static class MarketFixtures
{
    public static string Text(string source, string file)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            // The arguments are literals of the tests themselves, never user input.
            var candidate = Path.Combine(directory.FullName, "tests", "fixtures", "market", source, file);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);  // nosemgrep: csharp.lang.security.filesystem.unsafe-path-combine.unsafe-path-combine
            }
        }

        throw new FileNotFoundException($"tests/fixtures/market/{source}/{file} not found above the test binaries.");
    }

    public static JsonDocument Json(string source, string file) => JsonDocument.Parse(Text(source, file));
}
