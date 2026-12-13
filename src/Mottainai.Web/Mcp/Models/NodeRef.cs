namespace Mottainai.Web.Mcp.Models;

/// <summary>A category or tag by id and path, so a model can both quote it and pass it back.</summary>
public sealed record NodeRef(Guid Id, string Path);
