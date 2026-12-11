using System.Text.Json.Nodes;

namespace Mottainai.SpikeTools;

/// <summary>The latest dump of one saved session: <c>.spike-data/&lt;app&gt;/&lt;bank&gt;/&lt;session&gt;/dump-*</c>.</summary>
public sealed record SessionDump(
    string App,
    string Bank,
    string SessionFolder,
    string DumpFolder,
    JsonNode Session,
    IReadOnlyList<AccountDump> Accounts,
    JsonArray Manifest);
