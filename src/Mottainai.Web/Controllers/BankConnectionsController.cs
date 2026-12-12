using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.BankConnections;
using Mottainai.Web.Controllers.Requests;

namespace Mottainai.Web.Controllers;

/// <summary>Connecting banks. The fallback policy (Member) and the three CSRF layers apply; who may act on which row is decided by the handlers.</summary>
[ApiController]
public sealed class BankConnectionsController(IMediator mediator) : ControllerBase
{
    [HttpGet("api/banks/aspsps")]
    public async Task<IActionResult> Aspsps([FromQuery] Guid connectorId, [FromQuery] string country, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ListAspsps(connectorId, country), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("api/bank-connections")]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListBankConnections(), cancellationToken));

    [HttpGet("api/bank-connections/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetBankConnection(id), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>"Sync now". Accepted, not done: the import runs in the background and the page polls <c>GET /api/bank-connections/{id}</c>.</summary>
    [HttpPost("api/bank-connections/{id:guid}/sync")]
    public async Task<IActionResult> Sync(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SyncBankConnection(id), cancellationToken);

        return result.IsSuccess ? Accepted(result.Value) : this.ToProblem(result);
    }

    [HttpPost("api/bank-connections")]
    public async Task<IActionResult> Start([FromBody] StartBankConnectionRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new StartBankConnection(request.ConnectorId, request.AspspName, request.Country, request.PsuType), cancellationToken);

        return Started(result);
    }

    [HttpPost("api/bank-connections/{id:guid}/reconnect")]
    public async Task<IActionResult> Reconnect(Guid id, CancellationToken cancellationToken) => Started(await mediator.Send(new ReconnectBankConnection(id), cancellationToken));

    /// <summary>The same completion the redirect does, for a redirect that reached a browser with no session: the SPA posts the code and the state once the person has signed in.</summary>
    [HttpPost("api/bank-connections/complete")]
    public async Task<IActionResult> Complete([FromBody] CompleteBankConnectionRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CompleteBankConnection(request.Code, request.State, Error: null), cancellationToken);
        Response.Headers.CacheControl = "no-store";

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpDelete("api/bank-connections/{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RevokeBankConnection(id), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    private IActionResult Started(Application.Common.Result<StartedConnectionDto> result)
    {
        if (!result.IsSuccess)
        {
            return this.ToProblem(result);
        }

        Response.Headers.CacheControl = "no-store";

        return Ok(result.Value);
    }
}
