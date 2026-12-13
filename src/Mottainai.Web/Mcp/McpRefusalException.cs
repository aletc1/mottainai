using ModelContextProtocol;

namespace Mottainai.Web.Mcp;

/// <summary>
/// A refusal the application wrote itself (<see cref="McpRefusals"/>): curated text, safe to show the model. Any other <see cref="McpException"/>, the SDK's own included,
/// is not: <c>McpFilters</c> answers it with a fixed message.
/// </summary>
public sealed class McpRefusalException(string message) : McpException(message);
