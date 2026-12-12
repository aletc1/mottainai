using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.Web.Application.Commands.Connectors;

/// <summary>
/// Says in the log why a connector key operation failed, so a refusal by the key vault can be told apart from a bank outage. Only technical fields: the operation, the HTTP status, the
/// vault's error code (<c>BadParameter</c>...) and our own reason. Never the provider's message, which can echo what was sent.
/// </summary>
internal static partial class ConnectorFailureLog
{
    public static void KeyFailed(ILogger logger, BankProviderException exception) =>
        KeyFailed(logger, exception.Details.Operation, exception.Details.HttpStatus, exception.Details.ProviderErrorCode, (exception as ProviderErrorException)?.Reason ?? (exception as ConnectorMisconfiguredException)?.Reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A connector key operation failed: {Operation}, status {HttpStatus}, code {ProviderErrorCode}, reason {Reason}")]
    private static partial void KeyFailed(ILogger logger, string operation, int? httpStatus, string? providerErrorCode, string? reason);
}
