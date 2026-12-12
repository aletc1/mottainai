using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>Undoes an applied change set: each movement goes back to its "before" only if nobody changed it since; the others are skipped and reported. Undoing an undone set returns it as it is.</summary>
public sealed record UndoChangeSet(Guid Id, ChangeOrigin Origin) : IRequest<UndoChangeSet, ValueTask<Result<ChangeSetDto>>>;
