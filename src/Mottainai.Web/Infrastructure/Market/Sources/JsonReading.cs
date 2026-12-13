using System.Globalization;
using System.Text.Json;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>Tolerant reading of the sources' JSON: a missing or null property is <c>null</c>, never an exception (the format may change; the parsers decide when that is an error).</summary>
internal static class JsonReading
{
    public static JsonElement? Get(this JsonElement? element, string name) =>
        element is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

    public static JsonElement? Get(this JsonElement element, string name) => ((JsonElement?)element).Get(name);

    public static JsonElement? At(this JsonElement? element, int index) =>
        element is { ValueKind: JsonValueKind.Array } e && index < e.GetArrayLength() && e[index].ValueKind != JsonValueKind.Null ? e[index] : null;

    public static IEnumerable<JsonElement> Items(this JsonElement? element) =>
        element is { ValueKind: JsonValueKind.Array } e ? e.EnumerateArray() : [];

    public static decimal? Decimal(this JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.Number } e)
        {
            return null;
        }

        if (e.TryGetDecimal(out var value))
        {
            return value;
        }

        var asDouble = e.GetDouble();

        return double.IsFinite(asDouble) && Math.Abs(asDouble) < 7.9e27 ? (decimal)asDouble : null;
    }

    public static long? Long(this JsonElement? element) => element is { ValueKind: JsonValueKind.Number } e && e.TryGetInt64(out var value) ? value : (long?)element.Decimal();

    public static string? Text(this JsonElement? element) => element is { ValueKind: JsonValueKind.String } e ? e.GetString() : null;

    /// <summary>Yahoo's quoteSummary wraps numbers as <c>{"raw": 0.68, "fmt": "0.68"}</c>.</summary>
    public static decimal? Raw(this JsonElement? element) => element.Get("raw").Decimal() ?? element.Decimal();

    public static DateOnly? DateFromUnix(this JsonElement? element, long offsetSeconds = 0) =>
        element.Long() is { } seconds ? DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(seconds + offsetSeconds).UtcDateTime) : null;

    public static decimal? ParseDecimal(string? text) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
}
