using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

/// <summary>
/// Connector keys as local PEM files, for development and the end-to-end tests only: it exists so the connector wizard works without Azure. The private key is readable on disk, which is
/// exactly what Key Vault avoids, so it is registered only without <c>KeyVault:Uri</c> and either in Development or with <c>EnableBanking:LocalKeys:Path</c> set (start-up refuses that
/// together with a vault). <see cref="Signing.PemJwtSigner"/> reads the same files.
/// </summary>
public sealed class LocalConnectorKeyService(IOptions<EnableBankingOptions> options, TimeProvider clock) : IConnectorKeyService
{
    private const int KeySize = 2048;
    private const int ValidityMonths = 36;

    public Task<ConnectorKey> CreateKeyAsync(Guid connectorId, CancellationToken ct)
    {
        using var rsa = RSA.Create(KeySize);

        return Task.FromResult(Store(connectorId, rsa));
    }

    public Task<ConnectorKey> ImportPemAsync(Guid connectorId, byte[] pemUtf8, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pemUtf8);
        char[]? chars = null;
        try
        {
            chars = Encoding.UTF8.GetChars(pemUtf8);
            using var rsa = RSA.Create();
            try
            {
                rsa.ImportFromPem(chars);
                // A public key imports without error but cannot sign.
                rsa.ExportPkcs8PrivateKey().AsSpan().Clear();
            }
            catch (Exception exception) when (exception is CryptographicException or ArgumentException)
            {
                throw new ArgumentException("Not an RSA private key in PEM form.", nameof(pemUtf8));
            }

            if (rsa.KeySize < KeySize)
            {
                throw new ArgumentException($"The key must be RSA of at least {KeySize} bits.", nameof(pemUtf8));
            }

            return Task.FromResult(Store(connectorId, rsa));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pemUtf8);
            if (chars is not null)
            {
                Array.Clear(chars);
            }
        }
    }

    public Task DeleteAsync(string keyName, CancellationToken ct)
    {
        if (!ConnectorKeyNames.IsConnectorKey(keyName))
        {
            throw new ArgumentException("Not the name of a connector key.", nameof(keyName));
        }

        var file = LocalConnectorKeys.FileFor(options.Value, keyName);
        if (File.Exists(file))
        {
            File.Delete(file);
        }

        return Task.CompletedTask;
    }

    private ConnectorKey Store(Guid connectorId, RSA rsa)
    {
        var name = ConnectorKeyNames.For(connectorId);
        var file = LocalConnectorKeys.FileFor(options.Value, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        var pem = rsa.ExportPkcs8PrivateKeyPem();
        var streamOptions = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            // Readable by the developer only, like an ssh key.
            streamOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var stream = new FileStream(file, streamOptions))
        {
            stream.Write(Encoding.ASCII.GetBytes(pem));
        }

        var request = new CertificateRequest($"CN=mottainai-{name}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var now = clock.GetUtcNow();
        using var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.AddMonths(ValidityMonths));

        return new ConnectorKey(name, certificate.ExportCertificatePem());
    }
}
