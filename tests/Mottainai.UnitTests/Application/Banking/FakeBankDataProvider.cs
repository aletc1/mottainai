using Mottainai.Web.Application.Banking;

namespace Mottainai.UnitTests.Application.Banking;

/// <summary>Serves a fixed list of transaction pages; every other operation is unused by the tests that use it.</summary>
internal sealed class FakeBankDataProvider(params NormalizedTransactionsPage[] pages) : IBankDataProvider
{
    public List<TransactionsRequest> Requests { get; } = [];

    public Task<NormalizedTransactionsPage> GetTransactionsPageAsync(BankCall context, string accountUid, TransactionsRequest request, CancellationToken ct)
    {
        Requests.Add(request);

        return Task.FromResult(pages[Requests.Count - 1]);
    }

    public Task<ConnectorInfo> ValidateConnectorAsync(BankConnector connector, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<AspspInfo>> ListAspspsAsync(BankConnector connector, string country, CancellationToken ct) => throw new NotSupportedException();

    public Task<AuthorisationStarted> StartAuthorisationAsync(BankCall context, AuthorisationRequest request, CancellationToken ct) => throw new NotSupportedException();

    public Task<BankSession> CompleteAuthorisationAsync(BankCall context, string code, CancellationToken ct) => throw new NotSupportedException();

    public Task<BankSessionStatus> GetSessionAsync(BankCall context, string sessionId, CancellationToken ct) => throw new NotSupportedException();

    public Task RevokeSessionAsync(BankCall context, string sessionId, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<SessionAccountRef>> ListAccountsAsync(BankCall context, string sessionId, CancellationToken ct) => throw new NotSupportedException();

    public Task<NormalizedAccount> GetAccountDetailsAsync(BankCall context, string accountUid, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<NormalizedBalance>> GetBalancesAsync(BankCall context, string accountUid, CancellationToken ct) => throw new NotSupportedException();

    public AspspTraits GetAspspTraits(AspspRef aspsp) => new();
}
