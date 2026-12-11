namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>Bound from <c>EnableBanking:Spike</c>.</summary>
public sealed class SpikeOptions
{
    public const string SectionName = "EnableBanking:Spike";

    /// <summary>Where raw dumps go. Defaults to <c>.spike-data</c> at the repository root (git-ignored).</summary>
    public string? DataPath { get; set; }

    /// <summary>Registered redirect URL. Port 7443 is frozen: Enable Banking matches the URL exactly.</summary>
    public string RedirectUrl { get; set; } = "https://localhost:7443/banking/callback";

    /// <summary>Public IP sent as <c>Psu-Ip-Address</c> when a bank requires it; the loopback address is often rejected.</summary>
    public string? PsuIpAddress { get; set; }
}
