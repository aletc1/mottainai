namespace Mottainai.UnitTests.Architecture;

/// <summary>
/// The query filters and the SaveChanges guard are the application-level tenant isolation. These calls step around one or both, so they
/// are banned from the product code (docs/decisions/0002-tenancy-model.md). If a legitimate need appears (a system-scope maintenance
/// job), it goes into the allowlist here with a reason, in review.
/// </summary>
public class TenantFilterBypassTests
{
    // "ExecuteSql" also covers ExecuteSqlRaw, ExecuteSqlInterpolated and ExecuteSqlAsync; "SqlQuery" returns rows with no filter. FromSql composes with the filters.
    private static readonly string[] Banned = ["IgnoreQueryFilters", "ExecuteUpdate", "ExecuteDelete", "ExecuteSql", "SqlQuery"];

    // path relative to src/Mottainai.Web -> reason
    private static readonly Dictionary<string, string> Allowed = new()
    {
        ["Infrastructure/Persistence/MigrationRunner.cs"] = "migrate runs as the owner role and only applies migrations and the global MCC seed",
        ["Infrastructure/Persistence/AppRoleGrants.cs"] = "narrows the application role's rights after a migration, as the owner",
    };

    [Fact]
    public void ProductCode_DoesNotBypassTheTenantFiltersOrTheGuard()
    {
        var source = Path.Combine(RepositoryRoot(), "src", "Mottainai.Web");
        var offenders = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Select(f => (Full: f, Relative: Path.GetRelativePath(source, f).Replace(Path.DirectorySeparatorChar, '/')))
            .Where(f => !f.Relative.StartsWith("Infrastructure/Persistence/Migrations/", StringComparison.Ordinal)
                        && !f.Relative.StartsWith("obj/", StringComparison.Ordinal)
                        && !Allowed.ContainsKey(f.Relative))
            .SelectMany(f => Banned.Where(b => CodeWithoutComments(f.Full).Contains(b, StringComparison.Ordinal)).Select(b => $"{f.Relative}: {b}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    // Block comments, then everything after a "//" (a string literal with "//" in it would hide the rest of its line, which is acceptable here).
    private static string CodeWithoutComments(string file) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), @"/\*.*?\*/", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline),
            @"//[^\n]*",
            string.Empty);

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Mottainai.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
