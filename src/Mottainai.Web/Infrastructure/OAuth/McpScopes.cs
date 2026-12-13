namespace Mottainai.Web.Infrastructure.OAuth;

public static class McpScopes
{
    public const string Read = "finance.read";

    public const string Write = "finance.write";

    /// <summary>INV-2: prices, history, risk and descriptions of the global market data, plus the family's own saved analyses.</summary>
    public const string MarketRead = "market.read";

    /// <summary>INV-2: saving an investment analysis for the family. Only granted together with <see cref="MarketRead"/>.</summary>
    public const string InvestmentWrite = "investment.write";

    public const string OfflineAccess = "offline_access";

    public static readonly IReadOnlyList<string> All = [Read, Write, MarketRead, InvestmentWrite, OfflineAccess];

    /// <summary>What the server tells a client to ask for (the challenge and <c>scopes_supported</c>): everything but the refresh grant, which is not a data scope.</summary>
    public static readonly IReadOnlyList<string> Advertised = [Read, Write, MarketRead, InvestmentWrite];

    /// <summary>The scopes added after clients first registered (INV-2). A registration that predates them is served without them instead of being refused for asking.</summary>
    public static readonly IReadOnlyList<string> AddedLater = [MarketRead, InvestmentWrite];

    public static bool IsKnown(string scope) => All.Contains(scope, StringComparer.Ordinal);
}
