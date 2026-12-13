using System.Text.Json;
using System.Text.Json.Nodes;
using DispatchR;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Mcp.Models;

namespace Mottainai.Web.Mcp;

/// <summary>
/// Paths and ids of the two trees for one call. The tools speak in paths ("Housekeeping/Taxes") because that is what a model can write and read; the application
/// speaks in ids. Both trees are loaded once per call (they are small and tenant-scoped by the request), archived nodes included: reading an archived node is fine, writing
/// to one is refused by the application with its own code.
/// </summary>
public sealed class McpTreePaths(IMediator mediator)
{
    private readonly Dictionary<TreeKind, IReadOnlyList<TreeNodeDto>> _trees = [];

    /// <summary>Drops what was loaded, after a write in the same call, so the next read sees it.</summary>
    public void Reload() => _trees.Clear();

    public async Task<IReadOnlyList<TreeNodeDto>> NodesAsync(TreeKind kind, CancellationToken cancellationToken)
    {
        if (!_trees.TryGetValue(kind, out var nodes))
        {
            nodes = (await mediator.Send(new GetTree(kind, IncludeArchived: true), cancellationToken)).Unwrap();
            _trees[kind] = nodes;
        }

        return nodes;
    }

    /// <summary>The id of the node named by a path or an id (at most one of the two), or null when neither was given. An unknown path is a refusal naming it.</summary>
    public async Task<Guid?> ResolveAsync(TreeKind kind, string? path, Guid? id, string argument, CancellationToken cancellationToken)
    {
        if (path is not null && id is not null)
        {
            throw McpRefusals.Refuse("both-or-neither", $"give {argument}Path or {argument}Id, not both");
        }

        if (id is { } given)
        {
            return (await NodesAsync(kind, cancellationToken)).Any(n => n.Id == given) ? given : throw McpRefusals.Refuse("node-not-found", $"{argument}Id {given}");
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var normalised = Normalise(path);
        var node = (await NodesAsync(kind, cancellationToken)).FirstOrDefault(n => string.Equals(n.Path, normalised, StringComparison.OrdinalIgnoreCase));
        return node?.Id ?? throw McpRefusals.Refuse("path-not-found", $"{argument}Path \"{Truncate(normalised)}\"");
    }

    /// <summary>The node for a path, or null if it does not exist (for tools that create it when missing).</summary>
    public async Task<TreeNodeDto?> FindAsync(TreeKind kind, string path, CancellationToken cancellationToken) =>
        (await NodesAsync(kind, cancellationToken)).FirstOrDefault(n => string.Equals(n.Path, Normalise(path), StringComparison.OrdinalIgnoreCase));

    /// <summary>Every node of both trees by id (a movement's category and tags never share an id with the other tree).</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> PathsAsync(CancellationToken cancellationToken)
    {
        var all = new Dictionary<Guid, string>();
        foreach (var kind in new[] { TreeKind.Category, TreeKind.Tag })
        {
            foreach (var node in await NodesAsync(kind, cancellationToken))
            {
                all[node.Id] = node.Path;
            }
        }

        return all;
    }

    public async Task<NodeRef?> RefAsync(Guid? id, CancellationToken cancellationToken) =>
        id is { } value && (await PathsAsync(cancellationToken)).TryGetValue(value, out var path) ? new NodeRef(value, path) : null;

    /// <summary>The stored actions of a rule hold ids; the model writes (and reads) paths. This is the same document with the ids turned into paths.</summary>
    public async Task<JsonNode?> ActionsWithPathsAsync(JsonElement actions, CancellationToken cancellationToken)
    {
        if (JsonNode.Parse(actions.GetRawText()) is not JsonObject document)
        {
            return null;
        }

        var paths = await PathsAsync(cancellationToken);
        string PathOf(JsonNode? node) => node is not null && Guid.TryParse(node.GetValue<string>(), out var id) && paths.TryGetValue(id, out var path) ? path : "(deleted)";

        if (document.Remove("setCategory", out var category))
        {
            document["setCategoryPath"] = PathOf(category);
        }

        if (document.Remove("addTags", out var tags) && tags is JsonArray array)
        {
            document["addTagPaths"] = new JsonArray(array.Select(t => (JsonNode?)JsonValue.Create(PathOf(t))).ToArray());
        }

        return document;
    }

    /// <summary>The stored conditions with the IBAN hash taken out: the model never needs it (it gives an IBAN or a movement), and a stable pseudonym of a counterparty is better not handed out.</summary>
    public static JsonNode? RedactedConditions(JsonElement conditions)
    {
        var node = JsonNode.Parse(conditions.GetRawText());
        Redact(node);
        return node;
    }

    private static void Redact(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                // An IBAN is stored as {hash, masked}, or as {hash} alone when the rule was drafted from a movement; either way the hash is a stable pseudonym of one counterparty.
                if (obj.ContainsKey("hash") && obj.All(p => p.Key is "hash" or "masked"))
                {
                    obj.Remove("hash");
                }

                foreach (var child in obj.Select(p => p.Value).ToList())
                {
                    Redact(child);
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    Redact(child);
                }

                break;
        }
    }

    private static string Normalise(string path) => string.Join('/', path.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    private static string Truncate(string value) => value.Length <= 80 ? value : value[..80] + "…";
}
