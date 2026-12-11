namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>What the callback page shows: an HTTP status and label/value rows (counts and codes, never bank data).</summary>
public sealed record SpikeCallbackResult(int StatusCode, IReadOnlyList<KeyValuePair<string, string>> Rows);
