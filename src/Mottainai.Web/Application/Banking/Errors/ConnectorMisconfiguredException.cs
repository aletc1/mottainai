namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The connector cannot authenticate (wrong application id, wrong key or signature, key missing, redirect not allowed): an administrator has to fix it.</summary>
public class ConnectorMisconfiguredException(BankErrorDetails details, string? reason = null, Exception? innerException = null)
    : BankProviderException(details, reason, innerException);
