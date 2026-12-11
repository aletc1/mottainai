namespace Mottainai.Web.Infrastructure.EnableBanking.Models;

/// <summary>
/// The harmonised transaction. <c>Status</c> is BOOK, PDNG, ... and <c>CreditDebitIndicator</c> is CRDT or DBIT: the amount
/// itself is always positive. No field is a category.
/// </summary>
public sealed record Transaction(
    string? EntryReference,
    string? TransactionId,
    TransactionAmount TransactionAmount,
    string CreditDebitIndicator,
    string Status,
    DateOnly? BookingDate,
    DateOnly? ValueDate,
    DateOnly? TransactionDate,
    IReadOnlyList<string>? RemittanceInformation,
    string? MerchantCategoryCode,
    BankTransactionCode? BankTransactionCode,
    Party? Creditor,
    AccountIdentification? CreditorAccount,
    Party? Debtor,
    AccountIdentification? DebtorAccount);
