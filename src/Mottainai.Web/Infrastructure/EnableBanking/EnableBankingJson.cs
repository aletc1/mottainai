using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>JSON settings for the Enable Banking API: snake_case names, amounts sent as strings, nulls omitted.</summary>
public static class EnableBankingJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static T Deserialize<T>(byte[] body) =>
        JsonSerializer.Deserialize<T>(body, Options) ?? throw new JsonException("Enable Banking returned an empty JSON body.");
}
