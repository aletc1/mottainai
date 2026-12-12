using System.Text;
using System.Text.Json;
using Mottainai.Web.Application.Abstractions;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Adapters;
using Mottainai.Web.Infrastructure.EnableBanking.Mapping;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// <see cref="IBankDataProvider"/> over Enable Banking: the raw client for the HTTP, the pure mappers for the JSON, the adapter registry for what is specific to a
/// bank. A body that cannot be read is <c>ProviderError</c> with the reason <c>MALFORMED_RESPONSE</c>; the body itself is never put in the exception.
/// </summary>
public sealed class EnableBankingBankDataProvider(EnableBankingClient client, IIbanHasher hasher, AspspAdapterRegistry adapters) : IBankDataProvider
{
    public async Task<ConnectorInfo> ValidateConnectorAsync(BankConnector connector, CancellationToken ct) =>
        Read("application", null, await client.GetApplicationAsync(connector, ct), (root, _) => EnableBankingSessionMapper.MapApplication(root));

    public async Task<IReadOnlyList<AspspInfo>> ListAspspsAsync(BankConnector connector, string country, CancellationToken ct) =>
        Read("aspsps", null, await client.GetAspspsAsync(connector, country, ct), (root, _) => EnableBankingSessionMapper.MapAspsps(root));

    public async Task<AuthorisationStarted> StartAuthorisationAsync(BankCall context, AuthorisationRequest request, CancellationToken ct)
    {
        context = context with { Aspsp = request.Aspsp };
        var body = new AuthRequest(
            new AuthAccess(request.ValidUntil), new AuthAspsp(request.Aspsp.Name, request.Aspsp.Country), request.State, request.RedirectUrl, request.PsuType, request.Language);

        return Read("auth", context.Aspsp, await client.StartAuthorisationAsync(context, body, ct), (root, _) => EnableBankingSessionMapper.MapAuthorisation(root));
    }

    public async Task<BankSession> CompleteAuthorisationAsync(BankCall context, string code, CancellationToken ct) =>
        Read("sessions.create", context.Aspsp, await client.CreateSessionAsync(context, code, ct), EnableBankingSessionMapper.MapSession);

    public async Task<BankSessionStatus> GetSessionAsync(BankCall context, string sessionId, CancellationToken ct) =>
        Read("sessions.get", context.Aspsp, await client.GetSessionAsync(context, sessionId, ct), (root, _) => EnableBankingSessionMapper.MapSessionStatus(root));

    public async Task RevokeSessionAsync(BankCall context, string sessionId, CancellationToken ct) =>
        await client.DeleteSessionAsync(context, sessionId, ct);

    public async Task<IReadOnlyList<SessionAccountRef>> ListAccountsAsync(BankCall context, string sessionId, CancellationToken ct) =>
        (await GetSessionAsync(context, sessionId, ct)).Accounts;

    public async Task<NormalizedAccount> GetAccountDetailsAsync(BankCall context, string accountUid, CancellationToken ct)
    {
        var adapter = adapters.Resolve(context.Aspsp);

        return Read("details", context.Aspsp, await client.GetAccountDetailsAsync(context, accountUid, ct),
            (root, _) => EnableBankingMapper.MapAccount(root, accountUid, hasher, adapter));
    }

    public async Task<IReadOnlyList<NormalizedBalance>> GetBalancesAsync(BankCall context, string accountUid, CancellationToken ct) =>
        Read("balances", context.Aspsp, await client.GetBalancesAsync(context, accountUid, ct), (root, _) => EnableBankingMapper.MapBalances(root));

    public async Task<NormalizedTransactionsPage> GetTransactionsPageAsync(BankCall context, string accountUid, TransactionsRequest request, CancellationToken ct)
    {
        var adapter = adapters.Resolve(context.Aspsp);

        return Read("transactions", context.Aspsp, await client.GetTransactionsAsync(context, accountUid, request, ct),
            (root, _) => EnableBankingMapper.MapTransactionsPage(root, hasher, adapter));
    }

    public AspspTraits GetAspspTraits(AspspRef aspsp) => adapters.Resolve(aspsp).Traits;

    private static T Read<T>(string operation, AspspRef? aspsp, byte[] body, Func<JsonElement, string, T> map)
    {
        try
        {
            using var document = JsonDocument.Parse(body);

            return map(document.RootElement, Encoding.UTF8.GetString(body));
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
        {
            // Only the exception type travels on: the message of a JSON error can quote part of the body.
            throw new ProviderErrorException(new BankErrorDetails(operation, Aspsp: aspsp), "MALFORMED_RESPONSE");
        }
    }
}
