using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers;

/// <summary>The operations the category tree and the tag tree share. Everyone in the family may classify and manage both; the tenant filter keeps every other family out. The origin is always the UI here.</summary>
[ApiController]
public abstract class TreeControllerBase(IMediator mediator, TreeKind kind) : ControllerBase
{
    private const ChangeOrigin Origin = ChangeOrigin.Ui;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool archived, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetTree(kind, archived), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateNodeRequest request, CancellationToken cancellationToken)
    {
        if (!TryParse<CategoryKind>(request.Kind, out var categoryKind) || !TryParse<CategoryNature>(request.Nature, out var nature))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid-node");
        }

        var result = await mediator.Send(new CreateNode(kind, request.ParentId, request.Name, request.Path, categoryKind, nature, request.Color, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/rename")]
    public async Task<IActionResult> Rename(Guid id, [FromBody] RenameNodeRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RenameNode(kind, id, request.Name, Origin), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/move")]
    public async Task<IActionResult> Move(Guid id, [FromBody] MoveNodeRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new MoveNode(kind, id, request.ParentId, Origin), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/archive")]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ArchiveNode(kind, id, true, Origin), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/unarchive")]
    public async Task<IActionResult> Unarchive(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ArchiveNode(kind, id, false, Origin), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/merge")]
    public async Task<IActionResult> Merge(Guid id, [FromBody] MergeNodeRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new MergeNodes(kind, id, request.TargetId, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPut("{id:guid}/style")]
    public async Task<IActionResult> Style(Guid id, [FromBody] NodeStyleRequest request, CancellationToken cancellationToken)
    {
        if (!TryParse<CategoryNature>(request.Nature, out var nature))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid-style");
        }

        var result = await mediator.Send(new SetNodeStyle(kind, id, request.Color, nature, request.InheritNature, Origin), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    /// <summary>An empty text is "not given"; anything else must be a defined name of the enum.</summary>
    private static bool TryParse<TEnum>(string? text, out TEnum? value)
        where TEnum : struct, Enum
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!Enum.TryParse<TEnum>(text, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }
}
