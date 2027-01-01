using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Cards;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Controllers.Requests;

namespace Mottainai.Web.Controllers;

/// <summary>Credit cards imported from the bank's files (docs/credit-cards.md). A file is read in memory (the buffer threshold covers the whole request, so no temporary file) and never stored.</summary>
[ApiController]
[Route("api/cards")]
public sealed class CardsController(IMediator mediator) : ControllerBase
{
    private const int MaxFileBytes = 1024 * 1024;

    // The file plus the multipart envelope and the two dates.
    private const int MaxRequestBytes = MaxFileBytes + 16 * 1024;

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCardRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateCard(request.SettlementAccountId, request.Name ?? "", request.SettlementText ?? ""), cancellationToken);

        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ToProblem(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetCard(id), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCardRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateCard(id, request.Name ?? "", request.SettlementText ?? "", request.PurchasesFrom, request.ChargesIgnoredFrom), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteCard(id), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/imports/preview")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes, MemoryBufferThreshold = MaxRequestBytes)]
    public Task<IActionResult> Preview(Guid id, IFormFile file, [FromForm] DateOnly? purchasesFrom, [FromForm] DateOnly? chargesIgnoredFrom, CancellationToken cancellationToken) =>
        ImportAsync(id, file, purchasesFrom, chargesIgnoredFrom, save: false, cancellationToken);

    [HttpPost("{id:guid}/imports")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes, MemoryBufferThreshold = MaxRequestBytes)]
    public Task<IActionResult> Import(Guid id, IFormFile file, [FromForm] DateOnly? purchasesFrom, [FromForm] DateOnly? chargesIgnoredFrom, CancellationToken cancellationToken) =>
        ImportAsync(id, file, purchasesFrom, chargesIgnoredFrom, save: true, cancellationToken);

    private async Task<IActionResult> ImportAsync(Guid id, IFormFile file, DateOnly? purchasesFrom, DateOnly? chargesIgnoredFrom, bool save, CancellationToken cancellationToken)
    {
        if (file.Length is <= 0 or > MaxFileBytes)
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "unknown-card-file"));
        }

        using var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, cancellationToken);
        var result = await mediator.Send(new ImportCardStatement(id, content.ToArray(), purchasesFrom, chargesIgnoredFrom, save), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
