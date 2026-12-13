namespace Mottainai.Web.Mcp;

/// <summary>
/// The classification every tool must carry (ADR 0016). It is the source of truth for the call filter, and a test fails for a tool without it or whose SDK annotations
/// disagree: a tool that is not explicitly classified is refused, never assumed to be read-only.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class McpAccessAttribute(McpAccess access) : Attribute
{
    public McpAccess Access { get; } = access;
}
