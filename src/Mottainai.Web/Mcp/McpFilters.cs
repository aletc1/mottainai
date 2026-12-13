using System.Globalization;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Mottainai.Web.Mcp;

/// <summary>
/// The two filters every tool goes through (ADR 0016): the tool list shows only what the connection may use, and every call is checked again before the tool runs,
/// metered (writes have a lower quota), shielded (a refusal is a tool error a model can act on, an unexpected failure is a fixed message and never a stack trace or a
/// header) and audited with the tool name and the outcome, never the arguments or the result.
/// </summary>
public static partial class McpFilters
{
    /// <summary>
    /// A tool is listed only if it is classified (<see cref="McpAccessAttribute"/>) and the connection's scopes allow that class. The SDK's read-only hint is not used:
    /// it cannot say which scope a tool needs, and a market tool is read-only yet must stay hidden from a connection that has only finance access.
    /// </summary>
    public static McpRequestHandler<ListToolsRequestParams, ListToolsResult> ListTools(McpRequestHandler<ListToolsRequestParams, ListToolsResult> next) =>
        async (context, cancellationToken) =>
        {
            var result = await next(context, cancellationToken);
            var caller = context.Services!.GetRequiredService<McpCaller>();
            result.Tools = result.Tools.Where(tool => McpCatalogue.Tools.TryGetValue(tool.Name, out var access) && caller.Allows(access)).ToList();
            return result;
        };

    /// <summary>Prompts follow the same rule as tools.</summary>
    public static McpRequestHandler<ListPromptsRequestParams, ListPromptsResult> ListPrompts(McpRequestHandler<ListPromptsRequestParams, ListPromptsResult> next) =>
        async (context, cancellationToken) =>
        {
            var result = await next(context, cancellationToken);
            var caller = context.Services!.GetRequiredService<McpCaller>();
            result.Prompts = result.Prompts.Where(prompt => McpCatalogue.Prompts.TryGetValue(prompt.Name, out var access) && caller.Allows(access)).ToList();
            return result;
        };

    /// <summary>A prompt that is not classified, or that the scopes do not allow, is refused as if it did not exist for this connection.</summary>
    public static McpRequestHandler<GetPromptRequestParams, GetPromptResult> GetPrompt(McpRequestHandler<GetPromptRequestParams, GetPromptResult> next) =>
        async (context, cancellationToken) =>
        {
            var caller = context.Services!.GetRequiredService<McpCaller>();
            var name = context.Params?.Name ?? string.Empty;
            if (!caller.IsConnected || !McpCatalogue.Prompts.TryGetValue(name, out var access))
            {
                throw new McpProtocolException(McpRefusals.Describe("unknown-prompt"), McpErrorCode.InvalidParams);
            }

            if (!caller.Allows(access))
            {
                throw new McpProtocolException(McpRefusals.Describe(McpAccessRules.RefusalCode(access)), McpErrorCode.InvalidParams);
            }

            return await next(context, cancellationToken);
        };

    public static McpRequestHandler<CallToolRequestParams, CallToolResult> CallTool(McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
        async (context, cancellationToken) =>
        {
            var services = context.Services!;
            var caller = services.GetRequiredService<McpCaller>();
            var audit = services.GetRequiredService<McpAudit>();
            var tool = context.Params?.Name ?? "unknown";
            var access = (context.MatchedPrimitive as McpServerTool)?.Metadata.OfType<McpAccessAttribute>().Select(a => (McpAccess?)a.Access).FirstOrDefault();

            // The audit is written for every outcome, with a token that cannot be cancelled by the caller hanging up: the call may already have done its work.
            async Task<CallToolResult> Finish(CallToolResult result, string outcome)
            {
                try
                {
                    await audit.RecordAsync(caller, tool, outcome, CancellationToken.None);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogAuditFailed(services.GetRequiredService<ILoggerFactory>().CreateLogger("Mottainai.Mcp"), ex.GetType().Name);
                }

                return result;
            }

            if (access is null || !caller.IsConnected)
            {
                return await Finish(Refusal(McpRefusals.Describe(caller.IsConnected ? "tool-unavailable" : "unknown-tool")), "denied");
            }

            if (!caller.Allows(access.Value))
            {
                return await Finish(Refusal(McpRefusals.Describe(McpAccessRules.RefusalCode(access.Value))), "denied");
            }

            if (McpAccessRules.IsWrite(access.Value))
            {
                var wait = services.GetRequiredService<McpWriteQuota>().TryTake(caller.AuthorizationId, caller.UserId);
                if (wait > 0)
                {
                    return await Finish(Refusal(string.Create(CultureInfo.InvariantCulture, $"Too many changes in a short time. Wait {wait} seconds and retry. '{tool}' was not run.")), "limited");
                }
            }

            try
            {
                var result = await next(context, cancellationToken);
                return await Finish(result, result.IsError == true ? "refused" : "ok");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (McpRefusalException refusal)
            {
                return await Finish(Refusal(refusal.Message), "refused");
            }
            catch (ModelContextProtocol.McpException)
            {
                // Raised by the SDK, not by us: its text is not ours to vouch for, so the model gets a fixed one.
                return await Finish(Refusal($"'{tool}' could not be run with those arguments. Check the tool's description and try again."), "refused");
            }
            catch (Exception ex)
            {
                // Only the type and the tool name are logged: an exception message can carry a connection string, a path or financial data.
                LogToolFailed(services.GetRequiredService<ILoggerFactory>().CreateLogger("Mottainai.Mcp"), tool, ex.GetType().Name);
                return await Finish(Refusal($"'{tool}' failed unexpectedly. Check the current state (for example with list_change_sets) before retrying a change."), "error");
            }
        };

    public static CallToolResult Refusal(string message) => new() { IsError = true, Content = [new TextContentBlock { Text = message }] };

    [LoggerMessage(Level = LogLevel.Error, Message = "MCP tool {Tool} failed ({ExceptionType})")]
    private static partial void LogToolFailed(ILogger logger, string tool, string exceptionType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "MCP audit entry could not be written ({ExceptionType})")]
    private static partial void LogAuditFailed(ILogger logger, string exceptionType);
}
