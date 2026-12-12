namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The bank refuses more calls for now. <see cref="RetryAfter"/> is what the bank asked for, when it said; it can be hours.</summary>
public sealed class AspspRateLimitedException(BankErrorDetails details, TimeSpan? retryAfter, Exception? innerException = null)
    : BankProviderException(details, null, innerException)
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}
