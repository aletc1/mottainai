using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Investment;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Application.Commands.Market.Funnel;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Hosting;

namespace Mottainai.Web.Controllers;

/// <summary>The market explorer and the asset page. Global reference data, open to any signed-in member; nothing here is cached by the PWA (<c>/api</c> never is).</summary>
[ApiController]
[Route("api/market")]
public sealed class MarketController(IMediator mediator) : ControllerBase
{
    private const string Key = "{key:" + MarketKeyRouteConstraint.Name + "}";

    [HttpGet("instruments")]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromQuery] string? type, [FromQuery] bool derivatives, [FromQuery] int page = 1, [FromQuery] int size = 24, [FromQuery] bool noAlerts = false, [FromQuery] bool noDebtAlerts = false, [FromQuery] string? region = null, [FromQuery] string? sector = null, [FromQuery] string? industry = null, [FromQuery] bool inFocus = false, [FromQuery] string? screen = null, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new SearchInstruments(q, type, derivatives, page, size, noAlerts, noDebtAlerts, region, sector, industry, inFocus, screen), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Adds a stock or ETP the catalogue does not list, by its ISIN. An explicit action (a POST, behind the CSRF layers), never a side effect of a search.</summary>
    [HttpPost("instruments/lookup")]
    public async Task<IActionResult> Lookup([FromBody] LookupInstrumentRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new LookupInstrument(request.Isin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("instruments/" + Key)]
    public async Task<IActionResult> Get(string key, [FromQuery] string? currency, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetInstrument(key, currency), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("instruments/" + Key + "/history")]
    public async Task<IActionResult> History(string key, [FromQuery] string range = "1Y", [FromQuery] string? basis = null, [FromQuery] string? currency = null, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetInstrumentHistory(key, range, basis, currency), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("instruments/" + Key + "/simulation")]
    public async Task<IActionResult> Simulation(string key, [FromQuery] decimal initial, [FromQuery] decimal monthly, [FromQuery] int years = 5, [FromQuery] string? basis = null, [FromQuery] string? currency = null, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetSimulation(key, initial, monthly, years, basis, currency), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>The family's saved analysis (the latest, or <c>?version=</c>) and its versions. Only the family's own Claude writes one, over MCP: there is no endpoint that creates it.</summary>
    [HttpGet("instruments/" + Key + "/analysis")]
    public async Task<IActionResult> Analysis(string key, [FromQuery] int? version, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetInstrumentAnalysis(key, version), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpDelete("instruments/" + Key + "/analysis/{version:int}")]
    public async Task<IActionResult> DeleteAnalysis(string key, int version, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteInstrumentAnalysis(key, version), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    /// <summary>The focus of the weekly screen: a list of a scope (global, a region, a sector, an industry, a combination or an index) in a run. A deterministic screen with fixed rules, not a recommendation.</summary>
    [HttpGet("focus")]
    public async Task<IActionResult> Focus([FromQuery] string? scope, [FromQuery] Guid? run, [FromQuery] bool noAlerts = false, [FromQuery] bool noDebtAlerts = false, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetFocusList(scope, run, noAlerts, noDebtAlerts, WithAnalysisMarks: true), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("focus/changes")]
    public async Task<IActionResult> FocusChanges([FromQuery] string? scope, [FromQuery] Guid? run, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetFocusChanges(scope, run), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("runs")]
    public async Task<IActionResult> Runs(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListFunnelRuns(), cancellationToken));

    [HttpGet("instruments/" + Key + "/funnel")]
    public async Task<IActionResult> Funnel(string key, [FromQuery] Guid? run, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetInstrumentFunnel(key, run), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>The warning checks of a stock, with "Before you place an order" computed now. Computed by code from stored data, the same for everybody: general information, not advice.</summary>
    [HttpGet("instruments/" + Key + "/checks")]
    public async Task<IActionResult> Checks(string key, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetInstrumentChecks(key), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
