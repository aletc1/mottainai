namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The session was revoked or closed (by the user at the bank, or by us): the user must authorise again.</summary>
public class SessionRevokedException(BankErrorDetails details, string? reason = null, Exception? innerException = null)
    : BankProviderException(details, reason, innerException);
