namespace Mottainai.Web.Application.Banking.Errors;

/// <summary>The bank cannot serve the requested window (WRONG_TRANSACTIONS_PERIOD and friends). The sync engine reacts by trying a shorter one.</summary>
public sealed class TransactionsPeriodRejectedException(BankErrorDetails details) : ProviderErrorException(details);
