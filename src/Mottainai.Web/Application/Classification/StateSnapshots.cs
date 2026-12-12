using System.Text.Json;
using System.Text.Json.Serialization;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>The JSON a change set stores for the "before" and "after" of a movement. Ids and enum names only.</summary>
public static class StateSnapshots
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static string Serialize(ClassificationState state) =>
        JsonSerializer.Serialize(
            new Snapshot(state.CategoryId, state.MovementType.ToString(), state.Source?.ToString(), state.RuleId, state.Locked, [.. state.Tags.Select(t => new SnapshotTag(t.TagId, t.Source.ToString(), t.RuleId))], state.ChangeSetId),
            Json);

    public static ClassificationState Deserialize(string json)
    {
        var snapshot = JsonSerializer.Deserialize<Snapshot>(json, Json) ?? throw new InvalidOperationException("A change set item has no state.");

        return new ClassificationState(
            snapshot.CategoryId,
            Enum.Parse<MovementType>(snapshot.MovementType),
            snapshot.Source is null ? null : Enum.Parse<ClassificationSource>(snapshot.Source),
            snapshot.RuleId,
            snapshot.Locked,
            [.. snapshot.Tags.Select(t => new TagState(t.TagId, Enum.Parse<TagSource>(t.Source), t.RuleId)).OrderBy(t => t.TagId)],
            snapshot.ChangeSetId);
    }

    private sealed record Snapshot(Guid? CategoryId, string MovementType, string? Source, Guid? RuleId, bool Locked, List<SnapshotTag> Tags, Guid? ChangeSetId);

    private sealed record SnapshotTag(Guid TagId, string Source, Guid? RuleId);
}
