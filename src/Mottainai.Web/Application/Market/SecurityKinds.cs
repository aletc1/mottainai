namespace Mottainai.Web.Application.Market;

/// <summary>
/// What OpenFIGI's security type of a home listing says about a stock. Only an ordinary share is a company to rank: a depositary receipt (ADR, GDR, Singapore or Canadian DR, CDI, Dutch
/// certificate) is a claim on a share listed elsewhere, a fund or a preference share is something else, and a REIT is excluded by the taxonomy, not here.
/// </summary>
public static class SecurityKinds
{
    /// <summary>Unknown (null) is not excluded: the nightly job fills the type in, and an unknown one is reported in /admin, never silently dropped.</summary>
    public static bool IsOrdinaryShare(string? securityType) => securityType is null || securityType.Equals("Common Stock", StringComparison.OrdinalIgnoreCase) || securityType.Equals("REIT", StringComparison.OrdinalIgnoreCase);

    public static bool IsDepositaryReceipt(string? securityType) =>
        securityType is not null && (securityType.EndsWith(" DR", StringComparison.OrdinalIgnoreCase) || securityType is "ADR" or "GDR" or "CDI" or "Dutch Cert" or "NVDR");
}
