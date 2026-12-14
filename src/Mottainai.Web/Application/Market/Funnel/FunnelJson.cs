using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>The one way the funnel writes and reads its JSON columns: camel-case names, enums as text, a missing value left out.</summary>
public static class FunnelJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? Read<T>(string? json) => string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, Options);
}
