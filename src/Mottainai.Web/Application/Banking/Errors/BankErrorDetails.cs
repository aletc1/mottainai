namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>
/// The technical facts of a failed call, and nothing else: the provider's response text can echo bank data, so it never gets here.
/// <paramref name="Operation"/> is the endpoint name (for example <c>transactions</c>), not a URL.
/// </summary>
public sealed record BankErrorDetails(
    string Operation,
    int? HttpStatus = null,
    string? ProviderErrorCode = null,
    string? ProviderRequestId = null,
    AspspRef? Aspsp = null);
