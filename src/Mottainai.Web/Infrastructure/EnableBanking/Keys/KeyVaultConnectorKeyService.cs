using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Azure;
using Azure.Identity;
using Azure.Security.KeyVault.Certificates;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

/// <summary>
/// Connector keys as Key Vault certificates with a <b>non-exportable</b> key: the vault signs, the private key never leaves it, and only the public certificate comes back
/// to be uploaded to Enable Banking. The policy has no lifetime action: an automatic renewal would create a new key version and Enable Banking would reject the JWTs
/// (it only knows the certificate that was uploaded). Needs <c>Key Vault Certificates Officer</c> on the vault; signing later needs only <c>Crypto User</c>.
/// </summary>
public sealed class KeyVaultConnectorKeyService(IKeyVaultCertificates vault, TimeProvider clock) : IConnectorKeyService
{
    private const int KeySize = 2048;
    private const int ValidityMonths = 36;

    public async Task<ConnectorKey> CreateKeyAsync(Guid connectorId, CancellationToken ct)
    {
        var name = ConnectorKeyNames.For(connectorId);
        try
        {
            var cer = await Call("key.create", () => vault.CreateAsync(name, Policy(connectorId, KeySize), ct));

            return new ConnectorKey(name, ToPem(cer));
        }
        catch (Exception exception) when (!RefusedBeforeCreating(exception))
        {
            // The vault may have accepted the create before the call failed or was cancelled (a closed tab, a timeout while it was polled): remove what may be
            // there, so no certificate is left behind that nobody knows the name of (purge protection would keep it for 90 days).
            await TryDeleteAsync(name);
            throw;
        }
    }

    public async Task<ConnectorKey> ImportPemAsync(Guid connectorId, byte[] pemUtf8, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pemUtf8);
        var name = ConnectorKeyNames.For(connectorId);
        byte[]? pkcs12 = null;
        try
        {
            using var rsa = ReadPrivateKey(pemUtf8);
            if (rsa.KeySize < KeySize)
            {
                throw new ArgumentException($"The key must be RSA of at least {KeySize} bits.", nameof(pemUtf8));
            }

            var subject = Subject(connectorId);
            var request = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var now = clock.GetUtcNow();
            using var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.AddMonths(ValidityMonths));
            pkcs12 = certificate.Export(X509ContentType.Pkcs12);

            // Key Vault refuses an import whose policy does not say what the bytes are (400 BadParameter, "Property policy has invalid value"), proved against the real vault.
            var importPolicy = Policy(connectorId, rsa.KeySize);
            importPolicy.ContentType = CertificateContentType.Pkcs12;
            var cer = await Call("key.import", () => vault.ImportAsync(name, pkcs12, importPolicy, ct));

            return new ConnectorKey(name, ToPem(cer));
        }
        finally
        {
            // Nothing that held the private key outlives the call: the caller's buffer and the PKCS#12 are zeroed, the RSA object disposed above.
            CryptographicOperations.ZeroMemory(pemUtf8);
            if (pkcs12 is not null)
            {
                CryptographicOperations.ZeroMemory(pkcs12);
            }
        }
    }

    public async Task DeleteAsync(string keyName, CancellationToken ct)
    {
        if (!ConnectorKeyNames.IsConnectorKey(keyName))
        {
            throw new ArgumentException("Not the name of a connector key.", nameof(keyName));
        }

        try
        {
            await Call("key.delete", () => vault.DeleteAsync(keyName, ct));
        }
        catch (ProviderErrorException exception) when (exception.Details.HttpStatus == 404)
        {
            // Already gone: deleting twice is not an error.
        }
    }

    /// <summary>A refusal (no permission) or a conflict (the name is already taken, by a certificate that must not be touched) means nothing was created by this call.</summary>
    private static bool RefusedBeforeCreating(Exception exception) =>
        exception is BankProviderException { Details.HttpStatus: 401 or 403 or 409 } or ArgumentException;

    private async Task TryDeleteAsync(string name)
    {
        try
        {
            await vault.DeleteAsync(name, CancellationToken.None);
        }
        catch (Exception exception) when (exception is RequestFailedException or AuthenticationFailedException)
        {
            // Best effort: the original failure is the one that matters.
        }
    }

    private static CertificatePolicy Policy(Guid connectorId, int keySize)
    {
        var policy = new CertificatePolicy("Self", Subject(connectorId))
        {
            Exportable = false,
            KeyType = CertificateKeyType.Rsa,
            KeySize = keySize,
            ReuseKey = false,
            ValidityInMonths = ValidityMonths,
        };

        // Signing is the only use: this is what gives the key the `sign` operation that Crypto User then exercises.
        policy.KeyUsage.Add(CertificateKeyUsage.DigitalSignature);

        return policy;
    }

    private static string Subject(Guid connectorId) => $"CN=Mottainai connector {connectorId:N}";

    private static string ToPem(byte[] cer) => PemEncoding.WriteString("CERTIFICATE", cer);

    /// <summary>Reads the PEM through a char buffer that is wiped, not through a string, which cannot be.</summary>
    private static RSA ReadPrivateKey(byte[] pemUtf8)
    {
        var chars = new char[pemUtf8.Length];
        var rsa = RSA.Create();
        try
        {
            var length = Encoding.UTF8.GetChars(pemUtf8, chars);
            rsa.ImportFromPem(chars.AsSpan(0, length));

            // A public-key PEM imports without error: only a private key can be exported as PKCS#8.
            CryptographicOperations.ZeroMemory(rsa.ExportPkcs8PrivateKey());

            return rsa;
        }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException)
        {
            rsa.Dispose();
            throw new ArgumentException("The PEM is not an RSA private key.", nameof(pemUtf8));
        }
        finally
        {
            Array.Clear(chars);
        }
    }

    private static async Task<T> Call<T>(string operation, Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception exception) when (exception is RequestFailedException or AuthenticationFailedException)
        {
            throw Map(operation, exception);
        }
    }

    private static async Task Call(string operation, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is RequestFailedException or AuthenticationFailedException)
        {
            throw Map(operation, exception);
        }
    }

    private static BankProviderException Map(string operation, Exception exception) => exception switch
    {
        RequestFailedException { Status: 401 or 403 } failed => new ConnectorMisconfiguredException(new BankErrorDetails(operation, failed.Status), "KEY_VAULT_FORBIDDEN", exception),
        RequestFailedException { Status: 409 } failed => new ProviderErrorException(new BankErrorDetails(operation, failed.Status), "KEY_EXISTS", exception),
        RequestFailedException failed => new ProviderErrorException(new BankErrorDetails(operation, failed.Status, failed.ErrorCode), "KEY_VAULT_ERROR", exception),
        _ => new ConnectorMisconfiguredException(new BankErrorDetails(operation), "KEY_VAULT_FORBIDDEN", exception),
    };
}
