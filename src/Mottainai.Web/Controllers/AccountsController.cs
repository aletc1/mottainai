using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.BankAccounts;
using Mottainai.Web.Controllers.Requests;

namespace Mottainai.Web.Controllers;

/// <summary>The family's bank accounts. Everyone in the family sees and edits them; the tenant filter keeps every other family out.</summary>
[ApiController]
[Route("api/accounts")]
public sealed class AccountsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListBankAccounts(), cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateBankAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateBankAccount(id, request.Alias, request.Kind, request.IsActive, request.Holders ?? []), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpGet("{id:guid}/summary")]
    public async Task<IActionResult> Summary(Guid id, [FromQuery] string? month, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAccountSummary(id, month), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
