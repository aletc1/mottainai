using System.Reflection;
using ModelContextProtocol.Server;

namespace Mottainai.Web.Mcp;

/// <summary>
/// The access class of every tool and prompt, read once from their <see cref="McpAccessAttribute"/> by name. The list filters use it instead of the SDK's annotations
/// (a read-only hint says nothing about <em>which</em> scope a tool needs), and a tool or prompt that is not in it is never listed.
/// </summary>
public static class McpCatalogue
{
    public static readonly IReadOnlyDictionary<string, McpAccess> Tools = Build<McpServerToolTypeAttribute, McpServerToolAttribute>(a => a.Name);

    public static readonly IReadOnlyDictionary<string, McpAccess> Prompts = Build<McpServerPromptTypeAttribute, McpServerPromptAttribute>(a => a.Name);

    private static Dictionary<string, McpAccess> Build<TType, TMember>(Func<TMember, string?> name)
        where TType : Attribute
        where TMember : Attribute
    {
        var map = new Dictionary<string, McpAccess>(StringComparer.Ordinal);
        foreach (var type in typeof(McpCatalogue).Assembly.GetTypes().Where(t => t.GetCustomAttribute<TType>() is not null))
        {
            foreach (var method in type.GetMethods())
            {
                if (method.GetCustomAttribute<TMember>() is { } member && name(member) is { Length: > 0 } key && method.GetCustomAttribute<McpAccessAttribute>() is { } access)
                {
                    map[key] = access.Access;
                }
            }
        }

        return map;
    }
}
