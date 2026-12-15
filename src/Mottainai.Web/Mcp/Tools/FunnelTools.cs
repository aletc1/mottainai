using System.ComponentModel;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Commands.Market.Funnel;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp.Tools;

/// <summary>
/// The weekly screen for Claude (INV-6, scope <c>market.read</c>): thin adapters over the same handlers the API uses. They read stored results only and never call a source, so none of them is open-world. A deterministic screen with
/// fixed rules, not a recommendation: every answer says which run it is from and with which parameters. They read no bank data.
/// </summary>
[McpServerToolType]
public sealed class FunnelTools(IMediator mediator, McpUrls urls)
{
    private const string ScopeHelp = "global, region:US, region:Europe (also Japan, AsiaPacific, Canada, Other, which are not ranked unless the screen is widened), sector:technology, industry:software, region:US,sector:health, or index:ibex35. Omit for global.";

    [McpServerTool(Name = "get_funnel_status", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.MarketRead)]
    [Description("Where a stock stands in the weekly screen of the latest run: the stage it stopped at (universe, exclusions, filters, quality, price, scored) and the rule and value that stopped it, or its global rank, score and percentiles, the figures the rules used with their fiscal years and sources, its standing in the focus lists (since when, runs in a row) and its path through the last runs. A deterministic screen with fixed rules, not a recommendation. Quote these numbers; never recompute them.")]
    public async Task<object> GetFunnelStatus(
        [Description("The stock's key from search_instruments.")] string key,
        CancellationToken cancellationToken = default) =>
        McpFunnelMapper.Status((await mediator.Send(new GetInstrumentFunnel(key, null), cancellationToken)).Unwrap(), urls);

    [McpServerTool(Name = "get_valuation", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.MarketRead)]
    [Description("A stock's valuation range from the latest weekly run: three scenarios (pessimistic, base, optimistic) of earnings per share in five years times an exit price-to-earnings, discounted at 9 % a year, where today's price sits against them, and the implied yearly return at today's price. A range from fixed rules, not a forecast; without a range it says why (negative earnings, too few years of earnings...). Quote these numbers; never recompute them.")]
    public async Task<object> GetValuation(
        [Description("The stock's key from search_instruments.")] string key,
        CancellationToken cancellationToken = default) =>
        McpFunnelMapper.Valuation((await mediator.Send(new GetInstrumentFunnel(key, null), cancellationToken)).Unwrap(), urls);

    [McpServerTool(Name = "get_focus_list", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.MarketRead)]
    [Description("The list \"En el foco\" of a scope from a weekly run (the latest unless a run is given): the best companies by the screen's score, with their rank in the scope and globally, region, sector, score, where the price sits in the valuation range, the implied return, their movement since the previous run and since when they have been in the list. The global list takes at most five companies of a sector. A deterministic screen with fixed rules, not a recommendation.")]
    public async Task<object> GetFocusList(
        [Description(ScopeHelp)] string? scope = null,
        [Description("A run id from an earlier answer. Omit for the latest.")] string? run = null,
        CancellationToken cancellationToken = default) =>
        McpFunnelMapper.FocusList((await mediator.Send(new GetFocusList(scope, ParseRun(run)), cancellationToken)).Unwrap(), urls);

    [McpServerTool(Name = "get_focus_changes", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.MarketRead)]
    [Description("What changed in a list between a weekly run and the one before it: who entered (new rank), who exited (previous rank, the stage or rank now, and why: score, the rule that fails, missing data, or a change of the screen's parameters) and who moved (from, to). Stored for the global list and each region, computed from the two runs for the others. A deterministic screen with fixed rules, not a recommendation.")]
    public async Task<object> GetFocusChanges(
        [Description(ScopeHelp)] string? scope = null,
        [Description("A run id from an earlier answer. Omit for the latest.")] string? run = null,
        CancellationToken cancellationToken = default) =>
        McpFunnelMapper.FocusChanges((await mediator.Send(new GetFocusChanges(scope, ParseRun(run)), cancellationToken)).Unwrap(), urls);

    [McpServerTool(Name = "compare_with_sector", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.MarketRead)]
    [Description("A stock's figures from the latest weekly run (quality, free cash flow yield, EV to EBITDA, net debt to EBITDA, share growth, price to earnings) next to the median and the quartiles of its sector in the same run, with how many companies have each figure. Sectors with few companies are compared with everyone, and it says so. A deterministic screen with fixed rules, not a recommendation.")]
    public async Task<object> CompareWithSector(
        [Description("The stock's key from search_instruments.")] string key,
        CancellationToken cancellationToken = default) =>
        McpFunnelMapper.SectorComparison((await mediator.Send(new GetSectorComparison(key, null), cancellationToken)).Unwrap());

    private static Guid? ParseRun(string? run) =>
        string.IsNullOrWhiteSpace(run) ? null : Guid.TryParse(run, out var id) ? id : throw McpRefusals.Refuse("run-not-found");
}
