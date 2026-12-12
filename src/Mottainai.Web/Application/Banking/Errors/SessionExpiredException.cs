namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The session passed its validity (EXPIRED_SESSION): the user must authorise again.</summary>
public class SessionExpiredException(BankErrorDetails details, string? reason = null, Exception? innerException = null)
    : BankProviderException(details, reason, innerException);
