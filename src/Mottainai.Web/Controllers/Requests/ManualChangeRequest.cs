using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers.Requests;

/// <summary>What a person decides for movements: a category, a movement type, tags to add and remove, or "reset to automatic".</summary>
public sealed record ManualChangeRequest(Guid? CategoryId, string? MovementType, IReadOnlyList<Guid>? AddTags, IReadOnlyList<Guid>? RemoveTags, bool ResetToAutomatic)
{
    /// <summary>Null when the movement type is not one of the enum's names.</summary>
    public ManualChange? ToChange()
    {
        MovementType? type = null;
        if (!string.IsNullOrWhiteSpace(MovementType))
        {
            if (!Enum.TryParse<MovementType>(MovementType, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return null;
            }

            type = parsed;
        }

        return new ManualChange(CategoryId, type, AddTags ?? [], RemoveTags ?? [], ResetToAutomatic);
    }
}
