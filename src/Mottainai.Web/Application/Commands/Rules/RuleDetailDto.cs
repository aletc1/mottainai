namespace Mottainai.Web.Application.Commands.Rules;

public sealed record RuleDetailDto(RuleDto Rule, IReadOnlyList<RuleVersionDto> Versions);
