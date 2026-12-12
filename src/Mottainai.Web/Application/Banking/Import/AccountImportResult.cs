namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// What importing one account did. <paramref name="SoftErrorCode"/> is something that did not stop the account (balances or details could not be read, the pending movements could not be
/// asked for). <paramref name="DuplicateOfAccountId"/> is set instead of importing when the bank's account is the same real account as another one already known (same IBAN hash).
/// </summary>
public sealed record AccountImportResult(
    int New,
    int Updated,
    int Skipped,
    DateOnly? Oldest,
    DateOnly? Newest,
    string? Strategy,
    string? SoftErrorCode,
    Guid? DuplicateOfAccountId = null)
{
    public static AccountImportResult DuplicateOf(Guid accountId) => new(0, 0, 0, null, null, null, null, accountId);
}
