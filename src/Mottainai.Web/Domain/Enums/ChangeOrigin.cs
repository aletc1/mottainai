namespace Mottainai.Web.Domain.Enums;

/// <summary>Which entry point asked for a change: the SPA, the MCP server (S9) or the system itself (the post-sync hook).</summary>
public enum ChangeOrigin
{
    Ui,
    Mcp,
    System,
}
