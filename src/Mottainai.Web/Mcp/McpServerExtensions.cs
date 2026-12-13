using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Mcp;

/// <summary>The MCP server (S9): Streamable HTTP, stateless (every request stands alone, so any replica can serve any call), tools discovered from this assembly.</summary>
public static class McpServerExtensions
{
    public static IServiceCollection AddFamilyMcpServer(this IServiceCollection services)
    {
        services.AddSingleton<McpRateLimits>();
        services.AddSingleton<McpWriteQuota>();
        services.AddSingleton<McpAudit>();
        services.AddScoped<McpCaller>();
        services.AddScoped<McpTreePaths>();

        services.AddMcpServer(options =>
            {
                options.ServerInfo = new ModelContextProtocol.Protocol.Implementation { Name = "mottainai", Title = "Mottainai family finance", Version = "1.0.0" };
                options.ServerInstructions = McpGuidance.Text;
            })
            .WithHttpTransport(transport => transport.Stateless = true)
            .WithToolsFromAssembly(typeof(McpServerExtensions).Assembly)
            .WithPromptsFromAssembly(typeof(McpServerExtensions).Assembly)
            .WithRequestFilters(filters =>
            {
                filters.AddListToolsFilter(McpFilters.ListTools);
                filters.AddCallToolFilter(McpFilters.CallTool);
                filters.AddListPromptsFilter(McpFilters.ListPrompts);
                filters.AddGetPromptFilter(McpFilters.GetPrompt);
            });

        return services;
    }

    /// <summary>Only a principal the guard built from a valid bearer token reaches the endpoint, and only that one: the session cookie never does.</summary>
    public static WebApplication MapFamilyMcpServer(this WebApplication app)
    {
        app.MapMcp("/mcp").RequireAuthorization(AuthPolicies.Mcp);
        return app;
    }
}
