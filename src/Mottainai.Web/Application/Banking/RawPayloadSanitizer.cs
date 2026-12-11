using System.Text.Json.Nodes;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Banking;

/// <summary>
/// Masks every IBAN in a raw bank payload before it is stored as <c>jsonb</c>, so the database never holds a full IBAN while the
/// rest of the payload stays available for re-classification. Values of any property called <c>iban</c> are masked whatever they look
/// like; IBAN-shaped text elsewhere (remittance information, free text) is masked in place.
/// </summary>
public static class RawPayloadSanitizer
{
    private const string Redacted = "****";

    public static string Sanitise(string rawJson)
    {
        var root = JsonNode.Parse(rawJson);
        if (root is JsonValue value && value.TryGetValue<string>(out var text))
        {
            return JsonValue.Create(MaskInText(text)).ToJsonString();
        }

        Walk(root);
        return root?.ToJsonString() ?? "null";
    }

    // Containers are changed in place; only string leaves are replaced (a node cannot be assigned back into the slot it already occupies).
    private static void Walk(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    var child = obj[key];
                    if (child is JsonValue leaf && leaf.TryGetValue<string>(out var text))
                    {
                        obj[key] = JsonValue.Create(string.Equals(key, "iban", StringComparison.OrdinalIgnoreCase) ? MaskKnown(text) : MaskInText(text));
                    }
                    else
                    {
                        Walk(child);
                    }
                }

                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue leaf && leaf.TryGetValue<string>(out var text))
                    {
                        array[i] = JsonValue.Create(MaskInText(text));
                    }
                    else
                    {
                        Walk(array[i]);
                    }
                }

                break;
        }
    }

    private static string MaskKnown(string iban)
    {
        var normalised = Iban.Normalise(iban);
        return Iban.IsWellFormed(normalised) ? MaskedIban.From(normalised).Value : Redacted;
    }

    private static string MaskInText(string text)
    {
        var matches = Iban.FindInText(text);
        if (matches.Count == 0)
        {
            return text;
        }

        var result = new System.Text.StringBuilder();
        var position = 0;
        foreach (System.Text.RegularExpressions.Match match in matches)
        {
            result.Append(text, position, match.Index - position);
            result.Append(MaskKnown(match.Value));
            position = match.Index + match.Length;
        }

        result.Append(text, position, text.Length - position);
        return result.ToString();
    }
}
