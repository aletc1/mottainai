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

    // file name -> reason
    private static readonly Dictionary<string, string> Allowed = new()
    {
        ["MigrationRunner.cs"] = "migrate runs as the owner role and only applies migrations and the global MCC seed",
        ["AppRoleGrants.cs"] = "narrows the application role's rights after a migration, as the owner",
    };

    [Fact]
    public void ProductCode_DoesNotBypassTheTenantFiltersOrTheGuard()
    {
        var source = Path.Combine(RepositoryRoot(), "src", "Mottainai.Web");
        var offenders = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !Allowed.ContainsKey(Path.GetFileName(f)))
            .SelectMany(f => Banned.Where(b => CodeWithoutComments(f).Contains(b, StringComparison.Ordinal)).Select(b => $"{Path.GetFileName(f)}: {b}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static string CodeWithoutComments(string file) =>
        string.Join('\n', File.ReadLines(file).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));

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
