using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Commands.Connectors;
using Mottainai.Web.Controllers.Requests;

namespace Mottainai.Web.Controllers;

/// <summary>
/// Enable Banking connectors. Everyone in the family sees all of them; only a connector's owner sets it up, and only its owner or a family Owner deletes it (the handlers decide,
/// because that depends on the row). The fallback policy (Member) and the three CSRF layers apply to every action.
/// </summary>
[ApiController]
[Route("api/connectors")]
public sealed class ConnectorsController(IMediator mediator) : ControllerBase
{
    private const int MaxKeyFileBytes = 16 * 1024;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListConnectors(), cancellationToken));

    [HttpGet("setup")]
    public async Task<IActionResult> Setup(CancellationToken cancellationToken) => Ok(await mediator.Send(new GetConnectorSetup(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateConnectorRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateConnector(request.Name, request.Capacity), cancellationToken);

        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/key")]
    public async Task<IActionResult> CreateKey(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateConnectorKey(id), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>The fallback: a private key the person already registered. The file is read into a byte array, which the key service wipes.</summary>
    [HttpPost("{id:guid}/key/import")]
    [RequestSizeLimit(2 * MaxKeyFileBytes)]
    public async Task<IActionResult> ImportKey(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length is 0 or > MaxKeyFileBytes)
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-key"));
        }

        var pem = new byte[file.Length];
        await using (var stream = file.OpenReadStream())
        {
            await stream.ReadExactlyAsync(pem, cancellationToken);
        }

        var result = await mediator.Send(new ImportConnectorKey(id, pem), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("{id:guid}/certificate")]
    public async Task<IActionResult> Certificate(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetConnectorCertificate(id), cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result);
        }

        Response.Headers.CacheControl = "no-store";

        return File(System.Text.Encoding.ASCII.GetBytes(result.Value!), "application/x-pem-file", "mottainai-connector.pem");
    }

    [HttpPost("{id:guid}/validate")]
    public async Task<IActionResult> Validate(Guid id, [FromBody] ValidateConnectorRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ValidateConnector(id, request.ApplicationId), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary><c>data</c> is required on purpose: whether the imported data stays is a decision the caller makes every time.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] string? data, CancellationToken cancellationToken)
    {
        if (data is not ("keep" or "delete"))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "data-choice-required"));
        }

        var result = await mediator.Send(new DeleteConnector(id, DeleteData: data == "delete"), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}
