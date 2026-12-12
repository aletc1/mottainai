namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>
/// Base of every failure of a bank provider call. The message is built from <see cref="BankErrorDetails"/> only (technical ids and codes), so it is safe to log.
/// <see cref="Reason"/> is our own technical code when the provider gave none (<c>MALFORMED_RESPONSE</c>, <c>KEY_UNAVAILABLE</c>, ...).
/// </summary>
public abstract class BankProviderException(BankErrorDetails details, string? reason = null, Exception? innerException = null)
    : Exception(BuildMessage(details, reason), innerException)
{
    public BankErrorDetails Details { get; } = details;

    public string? Reason { get; } = reason;

    private static string BuildMessage(BankErrorDetails details, string? reason) =>
        $"Bank provider call '{details.Operation}' failed: status={details.HttpStatus?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-"} "
        + $"code={details.ProviderErrorCode ?? "-"} reason={reason ?? "-"} request={details.ProviderRequestId ?? "-"}";
}
