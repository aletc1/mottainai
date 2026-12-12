using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Abstractions;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// Turns what a person (or a model) wrote into what is stored. An IBAN is typed once and replaced by its keyed hash and its masked form (or copied from a movement with
/// <c>{"fromTransaction": id}</c>): the clear IBAN never reaches the database, a log or the audit trail. Category and tag paths (<c>setCategoryPath: "Housekeeping/Salary"</c>,
/// <c>addTagPaths</c>) become ids, and every id must be an active node of this family. Then the result is read with <see cref="RuleParser"/>, so a stored rule always parses.
/// </summary>
public sealed class RuleNormalizer(IAppDbContext db, IIbanHasher hasher)
{
    public async Task<NormalizedRule> NormalizeAsync(JsonElement conditions, JsonElement actions, CancellationToken cancellationToken)
    {
        var errors = new List<RuleError>();
        // A body that leaves one out binds to a default (undefined) element: that is an invalid rule, not a failure.
        var conditionsNode = conditions.ValueKind == JsonValueKind.Undefined ? null : JsonNode.Parse(conditions.GetRawText());
        var actionsNode = actions.ValueKind == JsonValueKind.Undefined ? null : JsonNode.Parse(actions.GetRawText());

        if (conditionsNode is not null)
        {
            await NormalizeConditionsAsync(conditionsNode, "/conditions", errors, cancellationToken);
        }

        if (actionsNode is JsonObject actionsObject)
        {
            await NormalizeActionsAsync(actionsObject, errors, cancellationToken);
        }

        var conditionsJson = conditionsNode?.ToJsonString() ?? "null";
        var actionsJson = actionsNode?.ToJsonString() ?? "null";
        if (errors.Count == 0)
        {
            errors.AddRange(RuleParser.ParseConditions(conditionsJson).Errors);
            errors.AddRange(RuleParser.ParseActions(actionsJson).Errors);
        }

        return new NormalizedRule(conditionsJson, actionsJson, errors);
    }

    private async Task NormalizeConditionsAsync(JsonNode node, string location, List<RuleError> errors, CancellationToken cancellationToken)
    {
        if (node is not JsonObject obj)
        {
            return;
        }

        foreach (var groupName in new[] { "all", "any" })
        {
            if (obj[groupName] is JsonArray children)
            {
                for (var i = 0; i < children.Count; i++)
                {
                    if (children[i] is { } child)
                    {
                        await NormalizeConditionsAsync(child, $"{location}/{groupName}/{i}", errors, cancellationToken);
                    }
                }
            }
        }

        if (obj["field"]?.GetValueKind() == JsonValueKind.String && obj["field"]!.GetValue<string>() == "counterpartyIban" && obj["value"] is JsonObject value)
        {
            await NormalizeIbanAsync(value, obj, $"{location}/value", errors, cancellationToken);
        }
    }

    private async Task NormalizeIbanAsync(JsonObject value, JsonObject condition, string location, List<RuleError> errors, CancellationToken cancellationToken)
    {
        if (value["iban"] is { } typed)
        {
            var normalised = typed.GetValueKind() == JsonValueKind.String ? Iban.Normalise(typed.GetValue<string>()) : "";
            if (!Iban.IsWellFormed(normalised))
            {
                errors.Add(new RuleError($"{location}/iban", "invalid-iban"));
                return;
            }

            // From here on only the hash and the masked form exist.
            condition["value"] = new JsonObject { ["hash"] = Convert.ToBase64String(hasher.Hash(normalised).AsSpan()), ["masked"] = MaskedIban.From(normalised).Value };
        }
        else if (value["fromTransaction"] is { } source)
        {
            if (source.GetValueKind() != JsonValueKind.String || !Guid.TryParse(source.GetValue<string>(), out var id))
            {
                errors.Add(new RuleError($"{location}/fromTransaction", "invalid-value"));
                return;
            }

            var hashes = await db.Transactions.Where(t => t.Id == id).Select(t => new { t.CounterpartyIbanHash }).ToListAsync(cancellationToken);
            if (hashes.Count == 0)
            {
                errors.Add(new RuleError($"{location}/fromTransaction", "transaction-not-found"));
            }
            else if (hashes[0].CounterpartyIbanHash is not { } hash)
            {
                errors.Add(new RuleError($"{location}/fromTransaction", "transaction-has-no-iban"));
            }
            else
            {
                condition["value"] = new JsonObject { ["hash"] = Convert.ToBase64String(hash.AsSpan()) };
            }
        }
    }

    private async Task NormalizeActionsAsync(JsonObject actions, List<RuleError> errors, CancellationToken cancellationToken)
    {
        var categories = await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken);
        var tags = await TreeStore.LoadAsync(db, TreeKind.Tag, cancellationToken);

        if (actions["setCategoryPath"] is { } categoryPath)
        {
            actions.Remove("setCategoryPath");
            if (categoryPath.GetValueKind() != JsonValueKind.String || categories.Resolve(categoryPath.GetValue<string>()) is not { } node)
            {
                errors.Add(new RuleError("/actions/setCategoryPath", categoryPath.GetValueKind() == JsonValueKind.String ? "path-not-found" : "invalid-value"));
            }
            else
            {
                actions["setCategory"] = node.Id.ToString();
            }
        }

        var tagIds = actions["addTags"] is JsonArray existing ? existing.Select(t => t?.DeepClone()).ToList() : [];
        if (actions["addTagPaths"] is JsonArray paths)
        {
            actions.Remove("addTagPaths");
            for (var i = 0; i < paths.Count; i++)
            {
                if (paths[i] is { } path && path.GetValueKind() == JsonValueKind.String && tags.Resolve(path.GetValue<string>()) is { } tag)
                {
                    tagIds.Add(JsonValue.Create(tag.Id.ToString()));
                }
                else
                {
                    errors.Add(new RuleError($"/actions/addTagPaths/{i}", "path-not-found"));
                }
            }

            actions["addTags"] = new JsonArray([.. tagIds]);
        }

        // Every id must be an active node of this family (the tenant filter already hides the other families' nodes).
        if (actions["setCategory"] is { } category && category.GetValueKind() == JsonValueKind.String && Guid.TryParse(category.GetValue<string>(), out var categoryId))
        {
            var found = categories.Find(categoryId);
            if (found is null || !found.IsActive)
            {
                errors.Add(new RuleError("/actions/setCategory", found is null ? "category-not-found" : "category-archived"));
            }
        }

        if (actions["addTags"] is JsonArray ids)
        {
            for (var i = 0; i < ids.Count; i++)
            {
                if (ids[i] is { } id && id.GetValueKind() == JsonValueKind.String && Guid.TryParse(id.GetValue<string>(), out var tagId))
                {
                    var found = tags.Find(tagId);
                    if (found is null || !found.IsActive)
                    {
                        errors.Add(new RuleError($"/actions/addTags/{i}", found is null ? "tag-not-found" : "tag-archived"));
                    }
                }
            }
        }
    }
}
