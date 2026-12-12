using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;

namespace Mottainai.Web.Infrastructure.EnableBanking.Signing;

/// <summary>
/// Signs with a local PEM file, for development and the sandbox. The key reference is the <c>Name</c> of an <c>EnableBanking:Apps</c> entry, whose
/// <c>PrivateKeyPath</c> comes from user-secrets. Never used in Azure: the key would have to exist on disk there.
/// </summary>
public sealed class PemJwtSigner(IOptions<EnableBankingOptions> options) : IJwtSigner, IDisposable
{
    private readonly Dictionary<string, RSA> _keys = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public Task<byte[]> SignRs256Async(string keyReference, byte[] sha256Digest, CancellationToken ct)
    {
        var rsa = GetKey(keyReference);

        return Task.FromResult(rsa.SignHash(sha256Digest, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var key in _keys.Values)
            {
                key.Dispose();
            }

            _keys.Clear();
        }
    }

    // One load per key: concurrent first calls would otherwise each parse the PEM and the loser's RSA, holding the private key, would never be disposed.
    private RSA GetKey(string keyReference)
    {
        lock (_gate)
        {
            if (!_keys.TryGetValue(keyReference, out var rsa))
            {
                rsa = Load(keyReference);
                _keys[keyReference] = rsa;
            }

            return rsa;
        }
    }

    private RSA Load(string keyReference)
    {
        string path;
        if (options.Value.Find(keyReference) is { } app)
        {
            path = app.PrivateKeyPath.StartsWith("~/", StringComparison.Ordinal)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), app.PrivateKeyPath[2..])
                : app.PrivateKeyPath;
        }
        else if (ConnectorKeyNames.IsConnectorKey(keyReference))
        {
            // A connector created through the app without Key Vault (development, end-to-end tests): LocalConnectorKeyService wrote the file.
            path = LocalConnectorKeys.FileFor(options.Value, keyReference);
        }
        else
        {
            throw Unavailable("UNKNOWN_APP");
        }

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(File.ReadAllText(path));

            return rsa;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException)
        {
            // The exception text can carry a path; only the technical reason leaves.
            rsa.Dispose();
            throw Unavailable("PEM_UNREADABLE", exception.GetType().Name);
        }
    }

    private static ConnectorMisconfiguredException Unavailable(string detail, string? inner = null) =>
        new(new BankErrorDetails("sign"), $"KEY_UNAVAILABLE:{detail}{(inner is null ? "" : $":{inner}")}");
}
