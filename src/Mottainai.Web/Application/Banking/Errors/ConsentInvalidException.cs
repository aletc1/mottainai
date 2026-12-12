namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The consent or access is no longer valid for this request (the session or account is gone, or the bank refuses access). The code says which.</summary>
public class ConsentInvalidException(BankErrorDetails details, string? reason = null, Exception? innerException = null)
    : BankProviderException(details, reason, innerException);
