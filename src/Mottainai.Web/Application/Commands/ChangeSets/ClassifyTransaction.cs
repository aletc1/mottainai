using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>
/// A single manual change from the explorer: applied at once, no draft, but still recorded as a one-movement change set (so it shows in the history and can be undone). The category, movement
/// type and tags set are the person's own and lock the movement against rules.
/// </summary>
public sealed record ClassifyTransaction(Guid TransactionId, ManualChange Change, ChangeOrigin Origin) : IRequest<ClassifyTransaction, ValueTask<Result<ChangeSetDto>>>;
