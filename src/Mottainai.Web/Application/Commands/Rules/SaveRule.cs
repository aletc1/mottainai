using System.Text.Json;
using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>
/// Creates a rule (<paramref name="Id"/> null) or saves a new version of one. The draft is normalised first (an IBAN becomes its hash, paths become ids) and refused with
/// <c>invalid-rule</c> if it does not parse: preview it to see why. Saving never touches a classified movement: applying the rule to the history is a separate, previewed change.
/// </summary>
public sealed record SaveRule(Guid? Id, string Name, int Priority, bool Enabled, JsonElement Conditions, JsonElement Actions, ChangeOrigin Origin) : IRequest<SaveRule, ValueTask<Result<RuleDto>>>;
