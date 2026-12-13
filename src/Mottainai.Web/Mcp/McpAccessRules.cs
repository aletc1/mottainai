namespace Mottainai.Web.Mcp;

/// <summary>What each <see cref="McpAccess"/> means for the call filter: whether it changes something (and so spends the write quota) and what to tell the model when the connection lacks it.</summary>
public static class McpAccessRules
{
    /// <summary>A change: it is metered with the write quota and must be annotated destructive.</summary>
    public static bool IsWrite(McpAccess access) => access is McpAccess.Write or McpAccess.InvestmentWrite;

    /// <summary>The <see cref="McpRefusals"/> code for a call the connection's scopes do not allow.</summary>
    public static string RefusalCode(McpAccess access) => access switch
    {
        McpAccess.Write => "write-access-needed",
        McpAccess.MarketRead => "market-access-needed",
        McpAccess.InvestmentWrite => "investment-write-needed",
        _ => "tool-unavailable",
    };
}
