namespace Mottainai.Web.Domain.Entities;

/// <summary>The path of a node of a category or tag tree: ids as hex without dashes, joined with dots (PostgreSQL <c>ltree</c> syntax).</summary>
public static class TreePaths
{
    public static string Label(Guid id) => id.ToString("N");

    public static string Root(Guid id) => Label(id);

    public static string Child(string parentPath, Guid id) => $"{parentPath}.{Label(id)}";
}
