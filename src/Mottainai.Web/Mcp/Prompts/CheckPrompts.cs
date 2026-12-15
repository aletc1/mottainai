using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Mottainai.Web.Mcp.Prompts;

/// <summary>
/// The prompt that asks Claude to explain a stock's warning checks (INV-7). Declared and enforced like <c>analyze_asset</c> (scope <c>market.read</c>). It only asks Claude to use the tools: it reads and writes nothing itself, and what Claude says stays in the
/// conversation (nothing is saved).
/// </summary>
[McpServerPromptType]
public static class CheckPrompts
{
    [McpServerPrompt(Name = "explain_checks", Title = "Explicar las comprobaciones / Explain the checks")]
    [McpAccess(McpAccess.MarketRead)]
    [Description("Explain in plain language the alerts and warnings of a stock's checks from Mottainai, with the figures behind them. General information computed with fixed rules, not a recommendation; it tells the person nothing to do.")]
    public static GetPromptResult ExplainChecks([Description("The stock: a name, a ticker or an ISIN.")] string asset)
    {
        var text = Text(asset);

        return new GetPromptResult
        {
            Description = "Explain the checks of a stock",
            Messages = [new PromptMessage { Role = Role.User, Content = new TextContentBlock { Text = text } }],
        };
    }

    public static string Text(string asset)
    {
        // The person typed it, but it is still folded into a prompt: one short line, no control characters.
        var name = new string(asset.Where(c => !char.IsControl(c)).ToArray()).Trim();
        name = name.Length > AnalysisPrompts.MaxAssetLength ? name[..AnalysisPrompts.MaxAssetLength] : name;

        return $"""
            Explain the warning checks of this stock with Mottainai's market tools: {name}

            1. Find it with search_instruments. If more than one result could be it, ask the person which one before going on. The checks exist for stocks only.
            2. Read its checks with get_checks. Start with the Alert lines, then the Warn lines. For each one say, in plain words: what the figure is, what the threshold was, the year or date and the source of the figure, and why it matters (name the technical term and say what it means). Use get_fundamentals, get_valuation or get_instrument only to give a line more context, never to compute a figure the app already gives.
            3. The checks answer six questions (expensive, business, growth, debt, risk, data). The growth lines are compound yearly rates over up to five years; say the years they cover and that a negative or missing starting point has no growth rate. Also explain initialScreen: nine demanding criteria that narrow down what is worth studying. Say which are met, not met, without data or not applicable; a criterion that is not met is a fact about the company, not an alert, and a missing one is never counted as met.
            4. Then the NoData lines: say what is missing and why (the reason), and that missing data is never good news. Mention the Info lines briefly, and say why a NotApplicable line does not apply to this company.
            5. Explain and describe; never say what the person should buy, sell or do with their money, and give no target price. The checks are information computed with fixed rules, not a recommendation: say so once. Quote the figures with their dates and sources; do not recompute them.
            6. Write for someone without financial training: plain words, short sentences, explain any term you need. Answer in the person's language. Do not save anything: this explanation stays in the conversation.
            """;
    }
}
