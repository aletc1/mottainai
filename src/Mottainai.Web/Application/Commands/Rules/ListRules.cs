using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>The family's rules by priority, enabled or not.</summary>
public sealed record ListRules : IRequest<ListRules, ValueTask<Result<IReadOnlyList<RuleDto>>>>;
