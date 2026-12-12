namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The bank or Enable Banking is not answering (timeout, 5xx, network): worth trying again later.</summary>
public class AspspUnavailableException(BankErrorDetails details, string? reason = null, Exception? innerException = null)
    : BankProviderException(details, reason, innerException);
