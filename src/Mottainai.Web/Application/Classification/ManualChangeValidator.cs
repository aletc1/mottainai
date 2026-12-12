using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>Checks a person's decision before it is planned: something to change, a category and tags that are active nodes of this family, and a movement type that exists.</summary>
public sealed class ManualChangeValidator(IAppDbContext db)
{
    public const int MaxTags = 50;

    /// <summary>A code if the change is not valid, otherwise null.</summary>
    public async Task<string?> ValidateAsync(ManualChange change, CancellationToken cancellationToken)
    {
        if (change.IsEmpty || (change.ResetToAutomatic && (change.CategoryId is not null || change.MovementType is not null))
            || change.AddTags.Count > MaxTags || change.RemoveTags.Count > MaxTags || change.AddTags.Intersect(change.RemoveTags).Any()
            || (change.MovementType is { } type && (type == MovementType.Unknown || !Enum.IsDefined(type))))
        {
            return "invalid-change";
        }

        if (change.CategoryId is { } category && !await db.Categories.AnyAsync(c => c.Id == category && c.IsActive, cancellationToken))
        {
            return "category-not-found";
        }

        var tags = change.AddTags.Distinct().ToList();
        if (tags.Count > 0 && await db.Tags.CountAsync(t => tags.Contains(t.Id) && t.IsActive, cancellationToken) != tags.Count)
        {
            return "tag-not-found";
        }

        return null;
    }
}
