using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Rules;

/// <summary>One rule with every version it has had.</summary>
public sealed record GetRule(Guid Id) : IRequest<GetRule, ValueTask<Result<RuleDetailDto>>>;
