using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>
/// Proposes applying a rule, as saved, to the whole history: a draft change set with its diff, expiring in 15 minutes, that a person (or the model's user) then applies or lets expire. A rule
/// that is disabled proposes reverting what it classified.
/// </summary>
public sealed record ProposeRuleApply(Guid RuleId, ChangeOrigin Origin) : IRequest<ProposeRuleApply, ValueTask<Result<ChangeSetDto>>>;
