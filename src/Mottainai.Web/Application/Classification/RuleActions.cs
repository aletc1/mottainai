using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>What a rule does to the movements it matches.</summary>
public sealed record RuleActions(Guid? CategoryId, IReadOnlyList<Guid> TagIds, MovementType? MovementType);
