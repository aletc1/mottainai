namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>One API call of a dump. It records how the call went, never what it returned.</summary>
public sealed record SpikeManifestEntry(string Account, string Call, int Page, int HttpStatus, string? ErrorCode, long ElapsedMs, string? Note);
