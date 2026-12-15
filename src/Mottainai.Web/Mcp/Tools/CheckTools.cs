using System.ComponentModel;
using DispatchR;
using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Infrastructure.OAuth;
using ModelContextProtocol.Server;

namespace Mottainai.Web.Mcp.Tools;

/// <summary>
/// The warning checks of a stock for Claude (INV-7, scope <c>market.read</c>): a thin adapter over the handler the API uses. It reads stored results and the market's hours and never calls a source, so it is not open-world. Information computed with fixed rules,
/// not a recommendation. It reads no bank data.
/// </summary>
[McpServerToolType]
public sealed class CheckTools(IMediator mediator, McpUrls urls)
{
    [McpServerTool(Name = "get_checks", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.MarketRead)]
    [Description("The warning checks of a stock, grouped under five questions (is it expensive, is it a good business, can it handle its debt, is it risky, is the data reliable): each line has its level (Ok, Warn, Alert, Info, NoData or NotApplicable), the figures and the thresholds that applied, the dates and sources, and why it matters. Also the counts, the version of the thresholds, the weekly run and risk-free reference used, and what to know before placing an order now (market hours). Information computed with fixed rules, not a recommendation. Quote these figures; never recompute them. NoData is never good news.")]
    public async Task<object> GetChecks(
        [Description("The stock's key from search_instruments.")] string key,
        CancellationToken cancellationToken = default) =>
        McpCheckMapper.Checks((await mediator.Send(new GetInstrumentChecks(key), cancellationToken)).Unwrap(), urls);
}
