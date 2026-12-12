using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>Enables or disables a rule (a new version). Disabling does not touch the movements it already classified: applying the rule again (a previewed change set) reverts them.</summary>
public sealed record SetRuleEnabled(Guid Id, bool Enabled, ChangeOrigin Origin) : IRequest<SetRuleEnabled, ValueTask<Result<RuleDto>>>;
