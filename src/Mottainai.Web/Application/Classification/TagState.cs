using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>One tag of a movement and where it came from.</summary>
public sealed record TagState(Guid TagId, TagSource Source, Guid? RuleId);
