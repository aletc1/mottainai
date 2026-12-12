using System.Text.Json;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Classification;

public static class ChangeSetMapper
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ChangeSetDto ToDto(ChangeSet set)
    {
        var skipped = ReadSkipped(set.Skipped);

        return new ChangeSetDto(
            set.Id, set.Status.ToString(), set.Origin.ToString(), set.Kind.ToString(), set.AuthorUserId, set.RuleId, set.RuleVersion, set.SyncRunId, set.ItemCount, skipped.Count,
            set.CreatedAt, set.ExpiresAt, set.AppliedAt, set.UndoneAt, JsonDocument.Parse(set.Summary).RootElement.Clone(), skipped);
    }

    public static string WriteSkipped(IReadOnlyList<SkippedItemDto> skipped) => JsonSerializer.Serialize(skipped, Json);

    private static List<SkippedItemDto> ReadSkipped(string? json) => json is null ? [] : JsonSerializer.Deserialize<List<SkippedItemDto>>(json, Json) ?? [];
}
