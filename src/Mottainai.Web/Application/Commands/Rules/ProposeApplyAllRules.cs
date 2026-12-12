using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>Proposes running every enabled rule, the MCC map and the sign over the whole history, as a draft change set. A person's choices stay.</summary>
public sealed record ProposeApplyAllRules(ChangeOrigin Origin) : IRequest<ProposeApplyAllRules, ValueTask<Result<ChangeSetDto>>>;
