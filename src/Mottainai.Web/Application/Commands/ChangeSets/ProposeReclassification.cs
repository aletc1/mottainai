using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>
/// Proposes a bulk reclassification of the movements named by <paramref name="TransactionIds"/> or matching <paramref name="Filter"/> (exactly one): a draft change set with its diff, applied
/// in a second step. The category, movement type and tags set here are the person's own and lock the movement against rules.
/// </summary>
public sealed record ProposeReclassification(IReadOnlyList<Guid>? TransactionIds, TransactionFilter? Filter, ManualChange Change, ChangeOrigin Origin) : IRequest<ProposeReclassification, ValueTask<Result<ChangeSetDto>>>;
