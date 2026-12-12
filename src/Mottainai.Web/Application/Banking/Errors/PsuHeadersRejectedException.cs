namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The bank wants the PSU headers and they were missing or invalid (PSU_HEADER_NOT_PROVIDED, PSU_HEADER_INVALID). The sync engine reacts by sending none for the rest of the run.</summary>
public sealed class PsuHeadersRejectedException(BankErrorDetails details) : ProviderErrorException(details);
