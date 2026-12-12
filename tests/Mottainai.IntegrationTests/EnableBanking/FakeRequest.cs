namespace Mottainai.IntegrationTests.EnableBanking;

/// <summary>What the fake API received. Header names are lower-cased.</summary>
internal sealed record FakeRequest(string Method, string Path, string Query, IReadOnlyDictionary<string, string> Headers, string Body)
{
    public string? Header(string name) => Headers.GetValueOrDefault(name.ToLowerInvariant());

    public bool Has(string name) => Headers.ContainsKey(name.ToLowerInvariant());

    /// <summary>The value of one query parameter, decoded.</summary>
    public string? Parameter(string name) =>
        Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .Where(parts => parts[0] == name)
            .Select(parts => parts.Length == 2 ? Uri.UnescapeDataString(parts[1]) : "")
            .FirstOrDefault();
}
