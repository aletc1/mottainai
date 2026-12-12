using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// What a person decides for a set of movements. Setting a category or a movement type locks them (rules never overwrite them); <paramref name="ResetToAutomatic"/> clears a lock and lets
/// the rules and the MCC map decide again. Tags are added as the person's own and removed whatever their source.
/// </summary>
public sealed record ManualChange(Guid? CategoryId, MovementType? MovementType, IReadOnlyList<Guid> AddTags, IReadOnlyList<Guid> RemoveTags, bool ResetToAutomatic)
{
    public bool IsEmpty => CategoryId is null && MovementType is null && AddTags.Count == 0 && RemoveTags.Count == 0 && !ResetToAutomatic;
}
