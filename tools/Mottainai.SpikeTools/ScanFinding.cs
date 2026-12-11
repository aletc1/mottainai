namespace Mottainai.SpikeTools;

/// <summary>A reason a fixture is not safe to commit. It names the rule and the file, never the matched value.</summary>
public sealed record ScanFinding(string File, string Rule, int Count);
