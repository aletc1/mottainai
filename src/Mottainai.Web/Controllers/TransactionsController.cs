using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Transactions;

namespace Mottainai.Web.Controllers;

/// <summary>The family's movements, mapped fields only. Nothing here is cached by the PWA: <c>/api</c> is never in the service worker.</summary>
[ApiController]
[Route("api/transactions")]
public sealed class TransactionsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? accountId,
        [FromQuery] Guid? holderId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] string? q,
        [FromQuery] string? status,
        [FromQuery] string? flag,
        [FromQuery] Guid? categoryId,
        [FromQuery] bool uncategorised,
        [FromQuery] Guid? tagId,
        [FromQuery] decimal? minAmount,
        [FromQuery] decimal? maxAmount,
        [FromQuery] string? sign,
        [FromQuery] string? movementType,
        [FromQuery] string? sort,
        [FromQuery] bool ascending,
        [FromQuery] bool joint,
        [FromQuery] string? nature,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new ListTransactions(accountId, holderId, from, to, q, status, page, pageSize, flag, categoryId, uncategorised, tagId, minAmount, maxAmount, sign, movementType, sort, ascending) { Joint = joint, Nature = nature }, cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetTransaction(id), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
