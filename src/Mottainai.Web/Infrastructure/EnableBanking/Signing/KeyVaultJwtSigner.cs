using System.Collections.Concurrent;
using Azure;
using Azure.Identity;
using Azure.Security.KeyVault.Keys.Cryptography;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;

namespace Mottainai.Web.Infrastructure.EnableBanking.Signing;

/// <summary>
/// Signs inside Key Vault with a non-exportable key: only the 32-byte digest leaves this process and only the signature comes back. The key reference is
/// the name of the Key Vault certificate (a certificate has a key of the same name) and must be a connector key (<c>eb-...</c>). Needs <c>Key Vault Crypto User</c> on the vault.
/// </summary>
public sealed class KeyVaultJwtSigner(Func<string, CryptographyClient> clientFactory) : IJwtSigner
{
    private readonly ConcurrentDictionary<string, CryptographyClient> _clients = new(StringComparer.Ordinal);

    public async Task<byte[]> SignRs256Async(string keyReference, byte[] sha256Digest, CancellationToken ct)
    {
        // Crypto User covers the whole vault (the Data Protection key too): only connector keys may be signed with, whatever reaches this value.
        if (!ConnectorKeyNames.IsConnectorKey(keyReference))
        {
            throw new ConnectorMisconfiguredException(new BankErrorDetails("sign"), "KEY_UNAVAILABLE");
        }

        var client = _clients.GetOrAdd(keyReference, clientFactory);
        try
        {
            var result = await client.SignAsync(SignatureAlgorithm.RS256, sha256Digest, ct);

            return result.Signature;
        }
        catch (RequestFailedException exception) when (exception.Status is 401 or 403 or 404)
        {
            // Missing key, no permission or no network rule: the connector cannot sign, which an administrator must fix.
            throw new ConnectorMisconfiguredException(new BankErrorDetails("sign", exception.Status), "KEY_UNAVAILABLE", exception);
        }
        catch (AuthenticationFailedException exception)
        {
            throw new ConnectorMisconfiguredException(new BankErrorDetails("sign"), "KEY_UNAVAILABLE", exception);
        }
        catch (RequestFailedException exception)
        {
            throw new ProviderErrorException(new BankErrorDetails("sign", exception.Status), "KEY_VAULT_ERROR", exception);
        }
    }
}
