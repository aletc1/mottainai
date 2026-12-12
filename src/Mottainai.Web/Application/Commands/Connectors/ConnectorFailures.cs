using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>Turns a provider failure into the technical code the connector wizard translates. Only status codes and our own reasons are read, never the provider's text.</summary>
public static class ConnectorFailures
{
    public static Result<T> From<T>(BankProviderException exception)
    {
        var (kind, code) = Classify(exception);

        return Result.Fail<T>(kind, code);
    }

    public static Result From(BankProviderException exception)
    {
        var (kind, code) = Classify(exception);

        return Result.Fail(kind, code);
    }

    public static string CodeOf(BankProviderException exception) => Classify(exception).Code;

    private static (ErrorKind Kind, string Code) Classify(BankProviderException exception) =>
        exception switch
        {
            ConnectorMisconfiguredException { Details.ProviderErrorCode: "REDIRECT_URI_NOT_ALLOWED" } => (ErrorKind.Invalid, "redirect-url-not-registered"),
            ConnectorMisconfiguredException { Reason: "KEY_VAULT_NOT_CONFIGURED" } => (ErrorKind.Unavailable, "key-service-unavailable"),
            ConnectorMisconfiguredException { Reason: { } reason } when reason.StartsWith("KEY_", StringComparison.Ordinal) => (ErrorKind.Unavailable, "key-unavailable"),
            // The key vault answered something we did not plan for (a refusal of the key, throttling, an outage): not the bank's fault, and not the same as a vault that is not configured.
            ProviderErrorException { Reason: "KEY_EXISTS" } => (ErrorKind.Conflict, "key-exists"),
            ProviderErrorException { Reason: { } reason } when reason.StartsWith("KEY_", StringComparison.Ordinal) => (ErrorKind.Unavailable, "key-unavailable"),
            ConnectorMisconfiguredException { Details.HttpStatus: 403 } => (ErrorKind.Invalid, "wrong-application-id"),
            ConnectorMisconfiguredException { Details.HttpStatus: 401 } => (ErrorKind.Invalid, "key-mismatch"),
            ConnectorMisconfiguredException => (ErrorKind.Invalid, "connector-misconfigured"),
            _ => (ErrorKind.Unavailable, "bank-provider-unavailable"),
        };
}
