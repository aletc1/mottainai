using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The classification of one movement: what a change set stores as "before" and "after". <c>Tags</c> are sorted by tag id so two states can be compared. <c>ChangeSetId</c> is provenance only
/// and is not part of the comparison.
/// </summary>
public sealed record ClassificationState(Guid? CategoryId, MovementType MovementType, ClassificationSource? Source, Guid? RuleId, bool Locked, IReadOnlyList<TagState> Tags, Guid? ChangeSetId = null)
{
    public bool SameAs(ClassificationState other) =>
        CategoryId == other.CategoryId && MovementType == other.MovementType && Source == other.Source && RuleId == other.RuleId && Locked == other.Locked && Tags.SequenceEqual(other.Tags);
}
