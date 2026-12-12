using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers;

/// <summary>The family's classification rules. Everyone in the family may write them; saving a rule never changes a movement, applying it to the history is a separate previewed change set.</summary>
[ApiController]
[Route("api/rules")]
public sealed class RulesController(IMediator mediator) : ControllerBase
{
    private const ChangeOrigin Origin = ChangeOrigin.Ui;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ListRules(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetRule(id), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SaveRule(null, request.Name, request.Priority, request.Enabled, request.Conditions, request.Actions, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SaveRule(id, request.Name, request.Priority, request.Enabled, request.Conditions, request.Actions, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/enable")]
    public async Task<IActionResult> Enable(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetRuleEnabled(id, true, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/disable")]
    public async Task<IActionResult> Disable(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SetRuleEnabled(id, false, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>A dry run: never writes. A draft that is not valid answers 200 with its errors.</summary>
    [HttpPost("preview")]
    public async Task<IActionResult> Preview([FromBody] PreviewRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new PreviewRule(request.RuleId, request.Name, request.Priority, request.Enabled, request.Conditions, request.Actions, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Proposes applying the rule to the whole history: a draft change set, applied in a second call.</summary>
    [HttpPost("{id:guid}/apply")]
    public async Task<IActionResult> Apply(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ProposeRuleApply(id, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("apply-all")]
    public async Task<IActionResult> ApplyAll(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ProposeApplyAllRules(Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("from-transaction/{transactionId:guid}")]
    public async Task<IActionResult> FromTransaction(Guid transactionId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DraftRuleFromTransaction(transactionId), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
