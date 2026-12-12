namespace Mottainai.Web.Application.Banking;

/// <summary>Where the bank sends people back to and what a new connector gets by default. Values come from configuration, never from a request.</summary>
public interface IBankingSettings
{
    /// <summary>The <c>redirect_url</c> sent in <c>POST /auth</c>: it must be registered exactly in the Enable Banking Control Panel.</summary>
    string CallbackUrl { get; }

    /// <summary>The URLs a connector owner registers: the production one and, in Development, the local one.</summary>
    IReadOnlyList<string> RedirectUrls { get; }

    /// <summary>The origin of the web app the person is sent back to (the SPA), without a trailing slash.</summary>
    string AppOrigin { get; }

    int DefaultConnectorCapacity { get; }

    /// <summary>Whether an Enable Banking Sandbox application may become an active connector (Development and tests only).</summary>
    bool AllowSandboxConnectors { get; }
}
