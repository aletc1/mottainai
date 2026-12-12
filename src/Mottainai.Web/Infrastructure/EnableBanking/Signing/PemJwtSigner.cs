using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.Web.Infrastructure.EnableBanking.Signing;

/// <summary>
/// Signs with a local PEM file, for development and the sandbox. The key reference is the <c>Name</c> of an <c>EnableBanking:Apps</c> entry, whose
/// <c>PrivateKeyPath</c> comes from user-secrets. Never used in Azure: the key would have to exist on disk there.
/// </summary>
public sealed class PemJwtSigner(IOptions<EnableBankingOptions> options) : IJwtSigner, IDisposable
{
    private readonly ConcurrentDictionary<string, RSA> _keys = new(StringComparer.Ordinal);

    public Task<byte[]> SignRs256Async(string keyReference, byte[] sha256Digest, CancellationToken ct)
    {
        var rsa = _keys.GetOrAdd(keyReference, Load);

        return Task.FromResult(rsa.SignHash(sha256Digest, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    public void Dispose()
    {
        foreach (var key in _keys.Values)
        {
            key.Dispose();
        }
    }

    private RSA Load(string keyReference)
    {
        var app = options.Value.Find(keyReference)
            ?? throw Unavailable("UNKNOWN_APP");

        var path = app.PrivateKeyPath.StartsWith("~/", StringComparison.Ordinal)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), app.PrivateKeyPath[2..])
            : app.PrivateKeyPath;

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
