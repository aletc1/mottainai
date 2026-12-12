using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>Applies a draft change set: atomic, and idempotent (applying an applied set returns it as it is). Movements that changed since the draft are skipped and listed, never overwritten.</summary>
public sealed record ApplyChangeSet(Guid Id, ChangeOrigin Origin) : IRequest<ApplyChangeSet, ValueTask<Result<ChangeSetDto>>>;
