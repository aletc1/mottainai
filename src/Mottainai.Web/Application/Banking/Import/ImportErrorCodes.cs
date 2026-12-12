using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Commands.Connectors;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>The technical code shown for a failed import. Built from the kind of failure and the provider's own code, never from any text it sent.</summary>
internal static class ImportErrorCodes
{
    private const int MaxLength = 100;

    public static string From(Exception exception)
    {
        var code = exception switch
        {
            SessionExpiredException => "session-expired",
            SessionRevokedException => "session-revoked",
            ConsentInvalidException consent => Kebab(consent.Details.ProviderErrorCode) ?? "consent-invalid",
            AspspRateLimitedException => "rate-limited",
            AspspUnavailableException => "bank-unavailable",
            ConnectorMisconfiguredException misconfigured => ConnectorFailures.CodeOf(misconfigured),
            TransactionsPeriodRejectedException => "period-rejected",
            PsuHeadersRejectedException => "psu-headers-rejected",
            ProviderErrorException provider => Kebab(provider.Reason) ?? Kebab(provider.Details.ProviderErrorCode) ?? "provider-error",
            BankProviderException => "provider-error",
            DbUpdateException => "database-error",
            InvalidOperationException { Message: "duplicate-iban" } => "duplicate-account",
            _ => "unexpected",
        };

        return code.Length > MaxLength ? code[..MaxLength] : code;
    }

    /// <summary>The whole session is over: every other account would fail the same way, so the run stops.</summary>
    public static bool EndsSession(Exception exception) => exception is SessionExpiredException or SessionRevokedException;

    private static string? Kebab(string? code) => string.IsNullOrWhiteSpace(code) ? null : code.Trim().Replace('_', '-').Replace(':', '-').ToLowerInvariant();
}
