using System.Security.Cryptography;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

/// <summary>Throwaway RSA key written to a temp file, standing in for an application's private key.</summary>
internal sealed class TestKeys : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mottainai-test-{Guid.NewGuid():N}.pem");

    public TestKeys()
    {
        Rsa = RSA.Create(2048);
        File.WriteAllText(_path, Rsa.ExportPkcs8PrivateKeyPem());
    }

    public RSA Rsa { get; }

    public string PrivateKeyPath => _path;

    public void Dispose()
    {
        Rsa.Dispose();
        File.Delete(_path);
    }
}
