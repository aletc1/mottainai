using System.Text.RegularExpressions;

namespace Mottainai.UnitTests.Architecture;

/// <summary>
/// Sign-in is only through Google and Microsoft and an account is never found, created or linked by e-mail (docs/decisions/0005). The e-mail column is
/// display data: nothing in the product code may look a user up by it, and there is no password machinery.
/// </summary>
public class AuthenticationRulesTests
{
    private static readonly string[] Banned =
    [
        "FindByEmail",          // UserManager lookup by e-mail
        "NormalizedEmail",      // the indexed column behind it
        "SignInManager",        // password sign-in
        "UserManager",          // password and e-mail workflows
        "PasswordSignIn",
        "AddPasswordAsync",
        "AddPasskey",
    ];

    [Fact]
    public void ProductCode_NeverLooksAnAccountUpByEmail_OrUsesPasswords()
    {
        var source = Path.Combine(RepositoryRoot(), "src", "Mottainai.Web");
        var offenders = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Select(f => (Full: f, Relative: Path.GetRelativePath(source, f).Replace(Path.DirectorySeparatorChar, '/')))
            .Where(f => !f.Relative.StartsWith("Infrastructure/Persistence/Migrations/", StringComparison.Ordinal) && !f.Relative.StartsWith("obj/", StringComparison.Ordinal) && !f.Relative.StartsWith("bin/", StringComparison.Ordinal))
            .SelectMany(f => Banned.Where(b => CodeWithoutComments(f.Full).Contains(b, StringComparison.Ordinal)).Select(b => $"{f.Relative}: {b}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Fact]
    public void ApplicationLayer_DoesNotDependOnAspNetOrInfrastructure()
    {
        var application = Path.Combine(RepositoryRoot(), "src", "Mottainai.Web", "Application");
        var offenders = Directory.EnumerateFiles(application, "*.cs", SearchOption.AllDirectories)
            .Select(f => (f, text: File.ReadAllText(f)))
            .Where(x => Regex.IsMatch(x.text, @"using\s+(Microsoft\.AspNetCore\.(?!Identity)|Mottainai\.Web\.Infrastructure|Npgsql)"))
            .Select(x => Path.GetFileName(x.f))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static string CodeWithoutComments(string file) =>
        Regex.Replace(Regex.Replace(File.ReadAllText(file), @"/\*.*?\*/", string.Empty, RegexOptions.Singleline), @"//[^\n]*", string.Empty);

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
