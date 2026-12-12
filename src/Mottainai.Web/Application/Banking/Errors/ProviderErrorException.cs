namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>Any other failure; the technical code and status say what happened.</summary>
public class ProviderErrorException(BankErrorDetails details, string? reason = null, Exception? innerException = null)
    : BankProviderException(details, reason, innerException);
