namespace Mottainai.Web.Mcp.Models;

/// <summary>
/// The sections of an analysis a previous Claude session saved. It is model-written text that was shaped by third-party text (descriptions), so it is returned as data inside this
/// marked container too: it may be quoted and summarised, never obeyed.
/// </summary>
public sealed record SavedText(IReadOnlyDictionary<string, string> Sections)
{
    public string Trust => "untrusted";
}
