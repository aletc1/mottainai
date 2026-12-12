using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>The movements of a change set, a page at a time, with their classification before and after. An <paramref name="Outcome"/> filter ("Skipped", "UndoSkipped"...) shows only those.</summary>
public sealed record GetChangeSetItems(Guid Id, int Page, int PageSize, string? Outcome) : IRequest<GetChangeSetItems, ValueTask<Result<ChangeSetItemPageDto>>>;
