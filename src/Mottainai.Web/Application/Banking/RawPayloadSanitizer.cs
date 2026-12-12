using System.Text.Json.Nodes;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Banking;

/// <summary>
/// Masks every IBAN in a raw bank payload before it is stored as <c>jsonb</c>, so the database never holds a full IBAN while the
/// rest of the payload stays available for re-classification. Values of any property whose name contains <c>iban</c>, and the
/// <c>identification</c> of an object whose <c>scheme_name</c> is IBAN, are masked whatever they look like; IBAN-shaped text elsewhere
/// (remittance information, free text) is replaced by the first four characters and a fixed mask: the matcher can swallow a short word
/// that follows the IBAN, so the last four characters of a text match cannot be trusted and are not kept.
/// </summary>
public static class RawPayloadSanitizer
{
    private const string Redacted = "****";

    public static string Sanitise(string rawJson)
    {
        var root = JsonNode.Parse(rawJson);
        if (root is JsonValue value && value.TryGetValue<string>(out var text))
        {
            return JsonValue.Create(MaskIbansInText(text)).ToJsonString();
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
                var identifiesAnIban = obj["scheme_name"] is JsonValue scheme && scheme.TryGetValue<string>(out var name) && name.Equals("IBAN", StringComparison.OrdinalIgnoreCase);
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    var child = obj[key];
                    if (child is JsonValue leaf && leaf.TryGetValue<string>(out var text))
                    {
                        var isIbanValue = key.Contains("iban", StringComparison.OrdinalIgnoreCase) || (identifiesAnIban && key == "identification");
                        obj[key] = JsonValue.Create(isIbanValue ? MaskKnown(text) : MaskIbansInText(text));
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
                        array[i] = JsonValue.Create(MaskIbansInText(text));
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

    /// <summary>Also for the plain-text columns (remittance information, counterparty name): free text can carry an IBAN too.</summary>
    public static string MaskIbansInText(string text)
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
            result.Append(Iban.Normalise(match.Value)[..4]).Append(" **** **** **** ****");
            position = match.Index + match.Length;
        }

        result.Append(text, position, text.Length - position);
        return result.ToString();
    }
}
