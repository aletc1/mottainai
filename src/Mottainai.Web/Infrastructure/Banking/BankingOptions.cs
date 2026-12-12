namespace Mottainai.Web.Infrastructure.Banking;

/// <summary>Configuration section <c>Banking</c>. Nothing here is secret.</summary>
public sealed class BankingOptions
{
    public const string SectionName = "Banking";

    /// <summary>The <c>redirect_url</c> sent to the bank. Unset: <c>Auth:PublicOrigin</c> plus <c>/banking/callback</c>. Local development sets the frozen <c>https://localhost:7443/banking/callback</c>.</summary>
    public string? CallbackUrl { get; set; }

    public int DefaultConnectorCapacity { get; set; } = 5;

    /// <summary>Lets a Sandbox application become an active connector. Always on in Development; keep it off in Azure.</summary>
    public bool AllowSandboxConnectors { get; set; }
}
