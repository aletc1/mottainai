using System.Text.Json;

namespace Mottainai.Web.Application.Classification;

public static class ChangeSetSummaries
{
    public const int SampleSize = 20;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ChangeSetSummary Build(IReadOnlyList<PlannedChange> items)
    {
        var categories = new Dictionary<(Guid? Category, string Currency), (int BeforeCount, int AfterCount, decimal BeforeTotal, decimal AfterTotal)>();
        void Add(Guid? category, string currency, int before, int after, decimal beforeTotal, decimal afterTotal)
        {
            var key = (category, currency);
            var current = categories.GetValueOrDefault(key);
            categories[key] = (current.BeforeCount + before, current.AfterCount + after, current.BeforeTotal + beforeTotal, current.AfterTotal + afterTotal);
        }

        var tags = new Dictionary<Guid, (int Added, int Removed)>();
        var movementChanges = 0;
        foreach (var item in items)
        {
            if (item.Before.CategoryId != item.After.CategoryId)
            {
                Add(item.Before.CategoryId, item.Currency, 1, 0, item.Amount, 0m);
                Add(item.After.CategoryId, item.Currency, 0, 1, 0m, item.Amount);
            }

            if (item.Before.MovementType != item.After.MovementType)
            {
                movementChanges++;
            }

            var before = item.Before.Tags.Select(t => t.TagId).ToHashSet();
            var after = item.After.Tags.Select(t => t.TagId).ToHashSet();
            foreach (var added in after.Except(before))
            {
                tags[added] = (tags.GetValueOrDefault(added).Added + 1, tags.GetValueOrDefault(added).Removed);
            }

            foreach (var removed in before.Except(after))
            {
                tags[removed] = (tags.GetValueOrDefault(removed).Added, tags.GetValueOrDefault(removed).Removed + 1);
            }
        }

        return new ChangeSetSummary(
            items.Count,
            [.. categories.OrderBy(c => c.Key.Currency, StringComparer.Ordinal).ThenBy(c => c.Key.Category).Select(c => new CategoryDiff(c.Key.Category, c.Key.Currency, c.Value.BeforeCount, c.Value.AfterCount, c.Value.BeforeTotal, c.Value.AfterTotal))],
            [.. tags.OrderBy(t => t.Key).Select(t => new TagDiff(t.Key, t.Value.Added, t.Value.Removed))],
            movementChanges,
            [.. items.Take(SampleSize).Select(i => i.TransactionId)]);
    }

    public static string Serialize(ChangeSetSummary summary) => JsonSerializer.Serialize(summary, Json);
}
