namespace Mottainai.Web.Application.Banking;

/// <summary>
/// Provider-neutral access to bank data. Calls throw <see cref="Errors.BankProviderException"/> subclasses; cancellation throws
/// <see cref="OperationCanceledException"/>. <c>StartAuthorisation</c>, <c>CompleteAuthorisation</c> and <c>RevokeSession</c> are never retried
/// (the authorisation code is single-use).
/// </summary>
public interface IBankDataProvider
{
    Task<ConnectorInfo> ValidateConnectorAsync(BankConnector connector, CancellationToken ct);

    Task<IReadOnlyList<AspspInfo>> ListAspspsAsync(BankConnector connector, string country, CancellationToken ct);

    Task<AuthorisationStarted> StartAuthorisationAsync(BankCall context, AuthorisationRequest request, CancellationToken ct);

    Task<BankSession> CompleteAuthorisationAsync(BankCall context, string code, CancellationToken ct);

    Task<BankSessionStatus> GetSessionAsync(BankCall context, string sessionId, CancellationToken ct);

    Task RevokeSessionAsync(BankCall context, string sessionId, CancellationToken ct);

    Task<IReadOnlyList<SessionAccountRef>> ListAccountsAsync(BankCall context, string sessionId, CancellationToken ct);

    Task<NormalizedAccount> GetAccountDetailsAsync(BankCall context, string accountUid, CancellationToken ct);

    Task<IReadOnlyList<NormalizedBalance>> GetBalancesAsync(BankCall context, string accountUid, CancellationToken ct);

    /// <summary>One page. To walk all of them use <see cref="TransactionPaging.ReadAllAsync"/>.</summary>
    Task<NormalizedTransactionsPage> GetTransactionsPageAsync(BankCall context, string accountUid, TransactionsRequest request, CancellationToken ct);

    AspspTraits GetAspspTraits(AspspRef aspsp);
}
