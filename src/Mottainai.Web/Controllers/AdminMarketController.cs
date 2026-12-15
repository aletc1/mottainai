using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Admin.Market;
using Mottainai.Web.Hosting;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Controllers;

/// <summary>The platform administrator's view of the global market data: source health, refresh runs, and the instruments that need a decision. No family data is reachable from here.</summary>
[ApiController]
[Route("api/admin/market")]
[Authorize(Policy = AuthPolicies.PlatformAdmin)]
public sealed class AdminMarketController(IMediator mediator) : ControllerBase
{
    private const string Key = "{key:" + MarketKeyRouteConstraint.Name + "}";

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken cancellationToken) => Ok(await mediator.Send(new GetMarketStatus(), cancellationToken));

    /// <summary>How far the official accounts reach per source and region, the companies stored without an instrument, and Yahoo against the official figures.</summary>
    [HttpGet("official")]
    public async Task<IActionResult> Official(CancellationToken cancellationToken) => Ok(await mediator.Send(new GetOfficialCoverage(), cancellationToken));

    [HttpGet("runs")]
    public async Task<IActionResult> Runs(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListMarketRuns(), cancellationToken));

    [HttpPost("runs")]
    public async Task<IActionResult> QueueRun([FromBody] QueueMarketRunRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new QueueMarketRun(request.Kind ?? string.Empty, request.Scope), cancellationToken);

        return result.IsSuccess ? Accepted() : this.ToProblem(result);
    }

    /// <summary>The weekly funnel for the administrator: the runs, the parameters and their version, the counts per stage and region, what was dropped and why, and the top of each region. "Run now" is <c>POST runs</c> with kind Funnel.</summary>
    [HttpGet("funnel")]
    public async Task<IActionResult> Funnel([FromQuery] Guid? run, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetFunnelAdmin(run), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>The warning checks for the administrator: thresholds and version, the risk-free reference, runs, counts and where data is missing. "Run now" is <c>POST runs</c> with kind Checks.</summary>
    [HttpGet("checks")]
    public async Task<IActionResult> Checks(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetChecksAdmin(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Sets the risk-free reference (a fraction: 0.025 is 2.5 %) with its label and date.</summary>
    [HttpPut("checks/reference")]
    public async Task<IActionResult> SetCheckReference([FromBody] SetCheckReferenceRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetCheckReference(request.Rate, request.Label ?? string.Empty, request.AsOf), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpGet("issues")]
    public async Task<IActionResult> Issues(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListMarketIssues(), cancellationToken));

    [HttpPut("instruments/" + Key + "/symbol")]
    public async Task<IActionResult> SetSymbol(string key, [FromBody] SetInstrumentSymbolRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetInstrumentSymbol(key, request.Symbol ?? string.Empty), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPut("instruments/" + Key + "/asset-class")]
    public async Task<IActionResult> SetAssetClass(string key, [FromBody] SetInstrumentAssetClassRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetInstrumentAssetClass(key, request.AssetClass ?? string.Empty), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPut("instruments/" + Key + "/classification")]
    public async Task<IActionResult> SetClassification(string key, [FromBody] SetInstrumentClassificationRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetInstrumentClassification(key, request.SectorKey ?? string.Empty, request.IndustryKey), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpDelete("instruments/" + Key + "/classification")]
    public async Task<IActionResult> ClearClassification(string key, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ClearInstrumentClassification(key), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPut("instruments/" + Key + "/issuer")]
    public async Task<IActionResult> SetIssuer(string key, [FromBody] SetInstrumentIssuerRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetInstrumentIssuer(key, request.Lei, request.SameAsKey), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}
