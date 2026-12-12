using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

/// <summary>Used where there is no <c>KeyVault:Uri</c> (local development): keys are local PEM files there, so creating or deleting a vault key is a configuration error.</summary>
public sealed class UnconfiguredConnectorKeyService : IConnectorKeyService
{
    public Task<ConnectorKey> CreateKeyAsync(Guid connectorId, CancellationToken ct) => throw NotConfigured("key.create");

    public Task<ConnectorKey> ImportPemAsync(Guid connectorId, byte[] pemUtf8, CancellationToken ct)
    {
        // Still wipe what the caller handed over.
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(pemUtf8);

        throw NotConfigured("key.import");
    }

    public Task DeleteAsync(string keyName, CancellationToken ct) => throw NotConfigured("key.delete");

    private static ConnectorMisconfiguredException NotConfigured(string operation) => new(new BankErrorDetails(operation), "KEY_VAULT_NOT_CONFIGURED");
}
