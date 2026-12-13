namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>Configuration section <c>Mcp</c>. The kill switch is on by default: the endpoint is useless without a person's consent anyway.</summary>
public sealed class McpOptions
{
    public const string SectionName = "Mcp";

    /// <summary>Off: <c>/mcp</c>, registration, the consent API and the discovery documents answer 404, authorisation is refused and refresh stops working.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// How long after a refresh the previous refresh token still works once. Claude retries a refresh that timed out (30 s), and a retry must not look like theft;
    /// anything later than this that presents a used token revokes the whole chain. Tests set it to zero.
    /// </summary>
    public TimeSpan RefreshReuseLeeway { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Calls per minute per connection (one OpenIddict authorisation).</summary>
    public int CallsPerMinutePerConnection { get; set; } = 120;

    /// <summary>Calls per minute per person, across all their connections.</summary>
    public int CallsPerMinutePerUser { get; set; } = 360;

    /// <summary>Calls running at once per connection; the next <see cref="QueuedCallsPerConnection"/> wait, the rest are refused.</summary>
    public int ConcurrentCallsPerConnection { get; set; } = 4;

    public int QueuedCallsPerConnection { get; set; } = 4;

    /// <summary>Tools that change something: lower on purpose.</summary>
    public int WritesPerMinutePerConnection { get; set; } = 30;

    public int WritesPerMinutePerUser { get; set; } = 60;

    /// <summary>Dynamic clients with no connection are deleted after this many days.</summary>
    public int DynamicClientRetentionDays { get; set; } = 30;

    /// <summary>
    /// Metadata-document client ids that are exempt from the fetch and new-client budgets (they are still fetched and fully validated). The budgets protect the server
    /// from strangers; they must never be what stops Claude itself from connecting.
    /// </summary>
    public List<string> TrustedMetadataClientIds { get; set; } = ["https://claude.ai/oauth/mcp-oauth-client-metadata"];

    /// <summary>Hosts whose Client ID Metadata Documents the server will fetch. Anything else must register through <c>/oauth/register</c>.</summary>
    public List<string> AllowedMetadataHosts { get; set; } = ["claude.ai", "claude.com"];
}
