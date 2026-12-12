using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Keys;

public sealed class LocalConnectorKeyServiceTests : IDisposable
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"mottainai-local-keys-{Guid.NewGuid():N}");
    private readonly IOptions<EnableBankingOptions> _options;
    private readonly LocalConnectorKeyService _service;

    public LocalConnectorKeyServiceTests()
    {
        _options = Options.Create(new EnableBankingOptions { LocalKeys = new EnableBankingLocalKeysOptions { Path = _directory } });
        _service = new LocalConnectorKeyService(_options, new FixedTimeProvider(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task CreateKey_ReturnsOnlyAPublicCertificate_AndTheSignerCanSignWithTheStoredKey()
    {
        var id = Guid.NewGuid();

        var key = await _service.CreateKeyAsync(id, Ct);

        key.KeyName.ShouldBe(ConnectorKeyNames.For(id));
        key.PublicCertificatePem.ShouldStartWith("-----BEGIN CERTIFICATE-----");
        key.PublicCertificatePem.ShouldNotContain("PRIVATE");
        using var signer = new PemJwtSigner(_options);
        var digest = SHA256.HashData([9, 9, 9]);
        var signature = await signer.SignRs256Async(key.KeyName, digest, Ct);
        using var certificate = X509Certificate2.CreateFromPem(key.PublicCertificatePem);
        certificate.GetRSAPublicKey()!.VerifyHash(digest, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).ShouldBeTrue();
    }

    [Fact]
    public async Task ImportPem_KeepsTheSameKey_AndWipesTheCallersBuffer()
    {
        using var existing = RSA.Create(2048);
        var pem = Encoding.ASCII.GetBytes(existing.ExportPkcs8PrivateKeyPem());

        var key = await _service.ImportPemAsync(Guid.NewGuid(), pem, Ct);

        pem.ShouldAllBe(b => b == 0);
        using var certificate = X509Certificate2.CreateFromPem(key.PublicCertificatePem);
        certificate.GetRSAPublicKey()!.ExportSubjectPublicKeyInfo().ShouldBe(existing.ExportSubjectPublicKeyInfo());
    }

    [Fact]
    public async Task ImportPem_RefusesAPublicKeyGarbageAndAShortKey_AndWipesTheBufferAnyway()
    {
        using var small = RSA.Create(1024);
        using var existing = RSA.Create(2048);
        foreach (var text in new[] { existing.ExportRSAPublicKeyPem(), "not a pem", small.ExportPkcs8PrivateKeyPem() })
        {
            var pem = Encoding.ASCII.GetBytes(text);

            await Should.ThrowAsync<ArgumentException>(() => _service.ImportPemAsync(Guid.NewGuid(), pem, Ct));

            pem.ShouldAllBe(b => b == 0);
        }

        Directory.Exists(_directory).ShouldBeFalse(); // nothing was stored for any of them
    }

    [Fact]
    public async Task Delete_RemovesTheFile_IsIdempotent_AndOnlyTouchesConnectorKeys()
    {
        var key = await _service.CreateKeyAsync(Guid.NewGuid(), Ct);
        File.Exists(LocalConnectorKeys.FileFor(_options.Value, key.KeyName)).ShouldBeTrue();

        await _service.DeleteAsync(key.KeyName, Ct);
        await _service.DeleteAsync(key.KeyName, Ct);

        File.Exists(LocalConnectorKeys.FileFor(_options.Value, key.KeyName)).ShouldBeFalse();
        await Should.ThrowAsync<ArgumentException>(() => _service.DeleteAsync("../outside", Ct));
    }

    [Fact]
    public async Task TheSigner_DoesNotReadAFileForANameThatIsNotAConnectorKey()
    {
        using var signer = new PemJwtSigner(_options);

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(() => signer.SignRs256Async("../etc/passwd", new byte[32], Ct));

        exception.Reason.ShouldBe("KEY_UNAVAILABLE:UNKNOWN_APP");
    }

    [Fact]
    public async Task TheKeyFile_IsReadableByItsOwnerOnly()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var key = await _service.CreateKeyAsync(Guid.NewGuid(), Ct);

        File.GetUnixFileMode(LocalConnectorKeys.FileFor(_options.Value, key.KeyName)).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
