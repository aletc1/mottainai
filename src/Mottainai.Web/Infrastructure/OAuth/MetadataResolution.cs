namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>The outcome of resolving a client id. A failure carries a fixed technical reason (never input), which becomes the error description of the OAuth response.</summary>
public sealed record MetadataResolution(bool Ok, string? Reason = null, bool Transient = false)
{
    public static MetadataResolution Success { get; } = new(true);

    public static MetadataResolution Fail(string reason) => new(false, reason);

    /// <summary>A refusal that says nothing about the client (a budget ran out): it must not be remembered against it.</summary>
    public static MetadataResolution Busy(string reason) => new(false, reason, true);
}
