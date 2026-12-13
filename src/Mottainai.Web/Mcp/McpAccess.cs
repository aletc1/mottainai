namespace Mottainai.Web.Mcp;

/// <summary>What a tool needs. Read-only tools need <c>finance.read</c>; everything else needs <c>finance.write</c>.</summary>
public enum McpAccess
{
    Read,
    Write,
}
