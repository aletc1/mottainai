using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Infrastructure.Banking;

public sealed class BankingSettings(IOptions<BankingOptions> banking, IOptions<AuthOptions> auth, IHostEnvironment environment) : IBankingSettings
{
    /// <summary>Registered in Enable Banking by hand and matched exactly, so it is frozen (CLAUDE.md, invariant 11).</summary>
    public const string LocalCallbackUrl = "https://localhost:7443/banking/callback";

    private const string CallbackPath = "/banking/callback";

    public string AppOrigin => string.IsNullOrWhiteSpace(auth.Value.PublicOrigin) ? "https://localhost:7443" : auth.Value.PublicOrigin.TrimEnd('/');

    public string CallbackUrl => string.IsNullOrWhiteSpace(banking.Value.CallbackUrl) ? AppOrigin + CallbackPath : banking.Value.CallbackUrl;

    public IReadOnlyList<string> RedirectUrls =>
        environment.IsDevelopment() ? [.. new[] { CallbackUrl, LocalCallbackUrl }.Distinct(StringComparer.Ordinal)] : [CallbackUrl];

    public int DefaultConnectorCapacity => banking.Value.DefaultConnectorCapacity;

    public bool AllowSandboxConnectors => banking.Value.AllowSandboxConnectors || environment.IsDevelopment();
}
