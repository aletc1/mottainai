using System.Text.Json;

namespace Mottainai.Web.Controllers.Requests;

/// <summary>A rule as written: <c>conditions</c> and <c>actions</c> are the JSON of the rule language (docs/classification.md). An IBAN is given as <c>{"iban": "..."}</c> and stored hashed.</summary>
public sealed record SaveRuleRequest(string Name, int Priority, bool Enabled, JsonElement Conditions, JsonElement Actions);
