using System.Globalization;
using System.Text.Json;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// Reads the two JSON documents of a rule (docs/classification.md): conditions (nested <c>all</c>/<c>any</c> groups of <c>{field, op, value}</c>) and actions. It validates the shape strictly
/// (an unknown field, operator or property is an error, with a JSON location to it) and compiles the conditions into one predicate. It never keeps a clear IBAN: a rule's IBAN is a hash.
/// </summary>
public static class RuleParser
{
    public const int MaxDepth = 3;
    public const int MaxConditions = 50;
    public const int MaxValueLength = 200;
    public const int MaxListLength = 100;

    private static readonly JsonDocumentOptions Options = new() { MaxDepth = 32 };

    public static ParsedConditions ParseConditions(string json, string location = "/conditions")
    {
        var errors = new List<RuleError>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, Options);
        }
        catch (JsonException)
        {
            return new ParsedConditions(null, [new RuleError(location, "invalid-json")]);
        }

        using (document)
        {
            var count = 0;
            var predicate = ParseNode(document.RootElement, location, 1, ref count, errors, mustBeGroup: true);

            return new ParsedConditions(errors.Count == 0 ? predicate : null, errors);
        }
    }

    public static ParsedActions ParseActions(string json, string location = "/actions")
    {
        var errors = new List<RuleError>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, Options);
        }
        catch (JsonException)
        {
            return new ParsedActions(null, [new RuleError(location, "invalid-json")]);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new ParsedActions(null, [new RuleError(location, "invalid-value")]);
            }

            Guid? category = null;
            var tags = new List<Guid>();
            MovementType? movement = null;
            foreach (var property in root.EnumerateObject())
            {
                var at = $"{location}/{property.Name}";
                switch (property.Name)
                {
                    case "setCategory":
                        if (property.Value.ValueKind == JsonValueKind.String && Guid.TryParse(property.Value.GetString(), out var id))
                        {
                            category = id;
                        }
                        else
                        {
                            errors.Add(new RuleError(at, "invalid-value"));
                        }

                        break;
                    case "addTags":
                        if (TryGuidList(property.Value, out var list))
                        {
                            tags.AddRange(list);
                        }
                        else
                        {
                            errors.Add(new RuleError(at, "invalid-value"));
                        }

                        break;
                    case "setMovementType":
                        if (property.Value.ValueKind == JsonValueKind.String && Enum.TryParse<MovementType>(property.Value.GetString(), ignoreCase: false, out var type) && type != MovementType.Unknown && Enum.IsDefined(type))
                        {
                            movement = type;
                        }
                        else
                        {
                            errors.Add(new RuleError(at, "invalid-value"));
                        }

                        break;
                    default:
                        // "setCategoryPath" is resolved to an id before a rule is stored, so a stored rule never has it.
                        errors.Add(new RuleError(at, "unknown-property"));
                        break;
                }
            }

            if (errors.Count == 0 && category is null && tags.Count == 0 && movement is null)
            {
                errors.Add(new RuleError(location, "no-actions"));
            }

            return new ParsedActions(errors.Count == 0 ? new RuleActions(category, [.. tags.Distinct()], movement) : null, errors);
        }
    }

    /// <summary>Both documents, or every error of both.</summary>
    public static (CompiledRule? Rule, IReadOnlyList<RuleError> Errors) Compile(Guid id, int version, string name, int priority, string conditions, string actions)
    {
        var parsedConditions = ParseConditions(conditions);
        var parsedActions = ParseActions(actions);
        IReadOnlyList<RuleError> errors = [.. parsedConditions.Errors, .. parsedActions.Errors];

        return errors.Count == 0 ? (new CompiledRule(id, version, name, priority, parsedConditions.Predicate!, parsedActions.Actions!), errors) : (null, errors);
    }

    private static RulePredicate? ParseNode(JsonElement element, string location, int depth, ref int count, List<RuleError> errors, bool mustBeGroup = false)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new RuleError(location, "invalid-value"));
            return null;
        }

        if (element.TryGetProperty("all", out _) || element.TryGetProperty("any", out _))
        {
            return ParseGroup(element, location, depth, ref count, errors);
        }

        if (mustBeGroup)
        {
            errors.Add(new RuleError(location, "group-required"));
            return null;
        }

        count++;
        if (count > MaxConditions)
        {
            if (count == MaxConditions + 1)
            {
                errors.Add(new RuleError(location, "too-many-conditions"));
            }

            return null;
        }

        return ParseCondition(element, location, errors);
    }

    private static RulePredicate? ParseGroup(JsonElement element, string location, int depth, ref int count, List<RuleError> errors)
    {
        if (depth > MaxDepth)
        {
            errors.Add(new RuleError(location, "too-deep"));
            return null;
        }

        var properties = element.EnumerateObject().ToList();
        if (properties.Count != 1)
        {
            errors.Add(new RuleError(location, "invalid-group"));
            return null;
        }

        var all = properties[0].Name == "all";
        var at = $"{location}/{properties[0].Name}";
        if (properties[0].Value.ValueKind != JsonValueKind.Array || properties[0].Value.GetArrayLength() == 0)
        {
            errors.Add(new RuleError(at, properties[0].Value.ValueKind == JsonValueKind.Array ? "empty-group" : "invalid-value"));
            return null;
        }

        var children = new List<RulePredicate>();
        var index = 0;
        foreach (var child in properties[0].Value.EnumerateArray())
        {
            var predicate = ParseNode(child, $"{at}/{index++}", depth + 1, ref count, errors);
            if (predicate is not null)
            {
                children.Add(predicate);
            }
        }

        if (children.Count != properties[0].Value.GetArrayLength())
        {
            return null;
        }

        var parts = children.ToArray();
        return all
            ? (input, context) => parts.All(p => p(input, context))
            : (input, context) => parts.Any(p => p(input, context));
    }

    private static RulePredicate? ParseCondition(JsonElement element, string location, List<RuleError> errors)
    {
        string? field = null;
        string? op = null;
        JsonElement? value = null;
        var valid = true;
        foreach (var property in element.EnumerateObject())
        {
            switch (property.Name)
            {
                case "field" when property.Value.ValueKind == JsonValueKind.String:
                    field = property.Value.GetString();
                    break;
                case "op" when property.Value.ValueKind == JsonValueKind.String:
                    op = property.Value.GetString();
                    break;
                case "value":
                    value = property.Value;
                    break;
                default:
                    errors.Add(new RuleError($"{location}/{property.Name}", property.Name is "field" or "op" ? "invalid-value" : "unknown-property"));
                    valid = false;
                    break;
            }
        }

        if (field is null || op is null)
        {
            errors.Add(new RuleError(location, field is null ? "field-required" : "operator-required"));
            return null;
        }

        var before = errors.Count;
        var predicate = Build(field, op, value, location, errors);

        return valid && errors.Count == before ? predicate : null;
    }

    private static RulePredicate? Build(string field, string op, JsonElement? value, string location, List<RuleError> errors)
    {
        var opAt = $"{location}/op";
        var valueAt = $"{location}/value";
        RulePredicate? Fail(string at, string code)
        {
            errors.Add(new RuleError(at, code));
            return null;
        }

        switch (field)
        {
            case "description":
            case "counterpartyName":
            case "text":
                return BuildText(field, op, value, opAt, valueAt, errors);

            case "counterpartyIban":
                return BuildIban(op, value, opAt, valueAt, errors);

            case "amount":
            case "absAmount":
                return BuildAmount(field == "absAmount", op, value, opAt, valueAt, errors);

            case "sign":
                if (op != "is")
                {
                    return Fail(opAt, "unknown-operator");
                }

                return value is { ValueKind: JsonValueKind.String } sign && sign.GetString() is "debit" or "credit"
                    ? (sign.GetString() == "debit" ? (i, _) => i.Amount < 0 : (i, _) => i.Amount > 0)
                    : Fail(valueAt, "invalid-value");

            case "currency":
                if (op != "equals")
                {
                    return Fail(opAt, "unknown-operator");
                }

                return value is { ValueKind: JsonValueKind.String } currency && currency.GetString() is { Length: 3 } code
                    ? (i, _) => string.Equals(i.Currency, code, StringComparison.OrdinalIgnoreCase)
                    : Fail(valueAt, "invalid-value");

            case "account":
            case "holder":
                if (op != "in")
                {
                    return Fail(opAt, "unknown-operator");
                }

                if (value is null || !TryGuidList(value.Value, out var ids))
                {
                    return Fail(valueAt, "invalid-value");
                }

                var set = ids.ToHashSet();
                return field == "account"
                    ? (i, _) => set.Contains(i.AccountId)
                    : (i, c) => c.HoldersByAccount.TryGetValue(i.AccountId, out var holders) && holders.Overlaps(set);

            case "mcc":
                return BuildMcc(op, value, opAt, valueAt, errors);

            case "bankTxCode":
            case "bankTxSubCode":
                if (op is not ("equals" or "contains"))
                {
                    return Fail(opAt, "unknown-operator");
                }

                if (value is not { ValueKind: JsonValueKind.String } codeText || !IsText(codeText.GetString()))
                {
                    return Fail(valueAt, "invalid-value");
                }

                var needle = TextNormalizer.Normalize(codeText.GetString());
                Func<RuleInput, string> pick = field == "bankTxCode" ? i => i.NormalizedBankTxCode : i => i.NormalizedBankTxSubCode;
                return op == "equals" ? (i, _) => pick(i) == needle : (i, _) => pick(i).Contains(needle, StringComparison.Ordinal);

            case "movementType":
                if (op != "in")
                {
                    return Fail(opAt, "unknown-operator");
                }

                if (value is not { ValueKind: JsonValueKind.Array } types || types.GetArrayLength() is 0 or > 20
                    || types.EnumerateArray().Any(t => t.ValueKind != JsonValueKind.String || !Enum.TryParse<MovementType>(t.GetString(), false, out var m) || !Enum.IsDefined(m)))
                {
                    return Fail(valueAt, "invalid-value");
                }

                var allowed = types.EnumerateArray().Select(t => Enum.Parse<MovementType>(t.GetString()!)).ToHashSet();
                return (i, _) => allowed.Contains(i.MovementType);

            case "dayOfMonth":
                if (op != "between")
                {
                    return Fail(opAt, "unknown-operator");
                }

                if (!TryRange(value, ["from", "to"], out var days) || !TryInt(days.GetValueOrDefault("from"), 1, 31, out var from) || !TryInt(days.GetValueOrDefault("to"), 1, 31, out var to))
                {
                    return Fail(valueAt, "invalid-value");
                }

                // 25..5 means from the 25th to the 5th of the next month.
                return from <= to ? (i, _) => i.BookingDate.Day >= from && i.BookingDate.Day <= to : (i, _) => i.BookingDate.Day >= from || i.BookingDate.Day <= to;

            case "date":
                if (op != "between")
                {
                    return Fail(opAt, "unknown-operator");
                }

                if (!TryRange(value, ["from", "to"], out var dates) || !TryOptionalDate(dates, "from", out var start) || !TryOptionalDate(dates, "to", out var end) || (start is null && end is null) || (start > end))
                {
                    return Fail(valueAt, "invalid-value");
                }

                return (i, _) => (start is null || i.BookingDate >= start) && (end is null || i.BookingDate <= end);

            default:
                return Fail($"{location}/field", "unknown-field");
        }
    }

    private static RulePredicate? BuildText(string field, string op, JsonElement? value, string opAt, string valueAt, List<RuleError> errors)
    {
        if (op is not ("contains" or "notContains" or "equals" or "startsWith" or "regex"))
        {
            errors.Add(new RuleError(opAt, "unknown-operator"));
            return null;
        }

        if (value is not { ValueKind: JsonValueKind.String } text || !IsText(text.GetString()))
        {
            errors.Add(new RuleError(valueAt, "invalid-value"));
            return null;
        }

        Func<RuleInput, IEnumerable<string>> texts = field switch
        {
            "description" => i => [i.NormalizedDescription],
            "counterpartyName" => i => [i.NormalizedCounterparty],
            _ => i => [i.NormalizedDescription, i.NormalizedCounterparty],
        };

        if (op == "regex")
        {
            if (!SafeRegex.TryCreate(text.GetString()!, out var regex, out var code))
            {
                errors.Add(new RuleError(valueAt, code!));
                return null;
            }

            return (i, _) => texts(i).Any(t => SafeRegex.IsMatch(regex!, t));
        }

        var needle = TextNormalizer.Normalize(text.GetString());
        return op switch
        {
            "contains" => (i, _) => texts(i).Any(t => t.Contains(needle, StringComparison.Ordinal)),
            "notContains" => (i, _) => texts(i).All(t => !t.Contains(needle, StringComparison.Ordinal)),
            "equals" => (i, _) => texts(i).Any(t => t == needle),
            _ => (i, _) => texts(i).Any(t => t.StartsWith(needle, StringComparison.Ordinal)),
        };
    }

    private static RulePredicate? BuildIban(string op, JsonElement? value, string opAt, string valueAt, List<RuleError> errors)
    {
        if (op == "isOwnAccount")
        {
            if (value is not null && value.Value.ValueKind is not JsonValueKind.True)
            {
                errors.Add(new RuleError(valueAt, "invalid-value"));
                return null;
            }

            return (i, c) => i.CounterpartyIbanHash is { } hash && c.OwnAccountHashes.Contains(hash);
        }

        if (op != "equals")
        {
            errors.Add(new RuleError(opAt, "unknown-operator"));
            return null;
        }

        if (value is not { ValueKind: JsonValueKind.Object } iban)
        {
            errors.Add(new RuleError(valueAt, "invalid-value"));
            return null;
        }

        // The IBAN is typed once and hashed before the rule is stored: a stored rule holds the hash and the masked form only.
        if (iban.TryGetProperty("iban", out _))
        {
            errors.Add(new RuleError($"{valueAt}/iban", "iban-not-hashed"));
            return null;
        }

        if (!TryStoredIbanHash(iban, out var expected))
        {
            errors.Add(new RuleError(valueAt, "invalid-iban-hash"));
            return null;
        }

        return (i, _) => i.CounterpartyIbanHash == expected;
    }

    private static bool TryStoredIbanHash(JsonElement iban, out IbanHash hash)
    {
        hash = default;
        if (!iban.TryGetProperty("hash", out var encoded) || encoded.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var bytes = new byte[IbanHash.Length];
        if (!Convert.TryFromBase64String(encoded.GetString()!, bytes, out var written) || written != IbanHash.Length)
        {
            return false;
        }

        hash = new IbanHash(bytes);
        return true;
    }

    private static RulePredicate? BuildAmount(bool absolute, string op, JsonElement? value, string opAt, string valueAt, List<RuleError> errors)
    {
        Func<RuleInput, decimal> amount = absolute ? i => Math.Abs(i.Amount) : i => i.Amount;
        if (op == "between")
        {
            if (!TryRange(value, ["min", "max"], out var range) || (!range.ContainsKey("min") && !range.ContainsKey("max"))
                || !TryOptionalDecimal(range, "min", out var min) || !TryOptionalDecimal(range, "max", out var max) || min > max)
            {
                errors.Add(new RuleError(valueAt, "invalid-value"));
                return null;
            }

            return (i, _) => (min is null || amount(i) >= min) && (max is null || amount(i) <= max);
        }

        if (op is not ("eq" or "gt" or "gte" or "lt" or "lte"))
        {
            errors.Add(new RuleError(opAt, "unknown-operator"));
            return null;
        }

        if (value is not { ValueKind: JsonValueKind.Number } number || !number.TryGetDecimal(out var limit))
        {
            errors.Add(new RuleError(valueAt, "invalid-value"));
            return null;
        }

        return op switch
        {
            "eq" => (i, _) => amount(i) == limit,
            "gt" => (i, _) => amount(i) > limit,
            "gte" => (i, _) => amount(i) >= limit,
            "lt" => (i, _) => amount(i) < limit,
            _ => (i, _) => amount(i) <= limit,
        };
    }

    private static RulePredicate? BuildMcc(string op, JsonElement? value, string opAt, string valueAt, List<RuleError> errors)
    {
        if (op == "in")
        {
            if (value is not { ValueKind: JsonValueKind.Array } codes || codes.GetArrayLength() is 0 or > MaxListLength || codes.EnumerateArray().Any(c => !IsMccCode(c)))
            {
                errors.Add(new RuleError(valueAt, "invalid-value"));
                return null;
            }

            var set = codes.EnumerateArray().Select(c => c.GetString()!).ToHashSet();
            return (i, _) => i.Mcc is not null && set.Contains(i.Mcc);
        }

        if (op != "between")
        {
            errors.Add(new RuleError(opAt, "unknown-operator"));
            return null;
        }

        if (!TryRange(value, ["from", "to"], out var range) || !range.TryGetValue("from", out var a) || !range.TryGetValue("to", out var b) || !IsMccCode(a) || !IsMccCode(b))
        {
            errors.Add(new RuleError(valueAt, "invalid-value"));
            return null;
        }

        var (low, high) = (int.Parse(a.GetString()!, CultureInfo.InvariantCulture), int.Parse(b.GetString()!, CultureInfo.InvariantCulture));
        return low > high
            ? Invalid(valueAt, errors)
            : (i, _) => int.TryParse(i.Mcc, CultureInfo.InvariantCulture, out var code) && code >= low && code <= high;
    }

    private static RulePredicate? Invalid(string at, List<RuleError> errors)
    {
        errors.Add(new RuleError(at, "invalid-value"));
        return null;
    }

    private static bool IsText(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= MaxValueLength;

    private static bool IsMccCode(JsonElement element) => element.ValueKind == JsonValueKind.String && element.GetString() is { Length: 4 } code && code.All(char.IsAsciiDigit);

    private static bool TryGuidList(JsonElement element, out List<Guid> ids)
    {
        ids = [];
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() is 0 or > MaxListLength)
        {
            return false;
        }

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || !Guid.TryParse(item.GetString(), out var id))
            {
                return false;
            }

            ids.Add(id);
        }

        return true;
    }

    /// <summary>An object with only the allowed property names.</summary>
    private static bool TryRange(JsonElement? value, string[] names, out Dictionary<string, JsonElement> range)
    {
        range = [];
        if (value is not { ValueKind: JsonValueKind.Object } obj)
        {
            return false;
        }

        foreach (var property in obj.EnumerateObject())
        {
            if (!names.Contains(property.Name))
            {
                return false;
            }

            range[property.Name] = property.Value;
        }

        return true;
    }

    private static bool TryInt(JsonElement element, int min, int max, out int value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value) && value >= min && value <= max;
    }

    private static bool TryOptionalDecimal(Dictionary<string, JsonElement> range, string name, out decimal? value)
    {
        value = null;
        if (!range.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDecimal(out var parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }

    private static bool TryOptionalDate(Dictionary<string, JsonElement> range, string name, out DateOnly? value)
    {
        value = null;
        if (!range.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String || !DateOnly.TryParseExact(element.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }
}
