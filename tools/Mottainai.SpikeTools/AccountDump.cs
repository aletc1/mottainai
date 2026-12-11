using System.Text.Json.Nodes;

namespace Mottainai.SpikeTools;

/// <summary>One account of a dump. <c>Main</c> holds the "longest"/default pass, <c>Pending</c> the explicit PDNG pass.</summary>
public sealed record AccountDump(
    string Label,
    JsonNode? Details,
    JsonNode? Balances,
    IReadOnlyList<JsonNode> Main,
    IReadOnlyList<JsonNode> Pending,
    int MainPages,
    int PendingPages);
