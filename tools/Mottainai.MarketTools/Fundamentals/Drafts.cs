using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>The draft mapping files of the spike (<c>docs/fundamentals-drafts/</c>): the probes read them, so the report measures exactly what is committed.</summary>
internal static class Drafts
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip };

    public static string Folder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Mottainai.slnx")))
            {
                return Path.Combine(directory.FullName, "docs", "fundamentals-drafts");
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    public static T Read<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Folder(), Path.GetFileName(file))), Json) ?? throw new InvalidOperationException($"{file} is empty.");
}
