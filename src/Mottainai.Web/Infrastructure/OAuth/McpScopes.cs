namespace Mottainai.Web.Infrastructure.OAuth;

public static class McpScopes
{
    public const string Read = "finance.read";

    public const string Write = "finance.write";

    public const string OfflineAccess = "offline_access";

    public static readonly IReadOnlyList<string> All = [Read, Write, OfflineAccess];

    public static bool IsKnown(string scope) => All.Contains(scope, StringComparer.Ordinal);
}
