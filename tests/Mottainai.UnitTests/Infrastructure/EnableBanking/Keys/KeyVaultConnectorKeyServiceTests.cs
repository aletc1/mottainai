using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Azure;
using Azure.Security.KeyVault.Certificates;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Keys;

public sealed class KeyVaultConnectorKeyServiceTests : IDisposable
{
    private static readonly Guid ConnectorId = Guid.Parse("0197f2a4-9c1e-7b3d-8e55-3a7f0c2d9b41");

    private readonly FakeKeyVaultCertificates _vault = new();
    private readonly KeyVaultConnectorKeyService _service;
    private readonly RSA _rsa = RSA.Create(2048);

    public KeyVaultConnectorKeyServiceTests() => _service = new KeyVaultConnectorKeyService(_vault, TimeProvider.System);

    public void Dispose() => _rsa.Dispose();

    [Fact]
    public async Task Create_AsksForANonExportableRsaKeyAndNeverAutoRenews()
    {
        await _service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken);

        var policy = _vault.Policy.ShouldNotBeNull();
        policy.Exportable.ShouldBe(false);
        policy.KeyType.ShouldBe(CertificateKeyType.Rsa);
        policy.KeySize.ShouldBe(2048);
        policy.ReuseKey.ShouldBe(false);
        policy.IssuerName.ShouldBe("Self");
        policy.Subject.ShouldBe("CN=Mottainai connector 0197f2a49c1e7b3d8e553a7f0c2d9b41");
        policy.ValidityInMonths.ShouldBe(36);
        policy.KeyUsage.ShouldBe([CertificateKeyUsage.DigitalSignature]);

        // A renewal would make a new key version that Enable Banking does not know: no lifetime action at all.
        policy.LifetimeActions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Create_NamesTheKeyAfterTheConnector_AndReturnsOnlyThePublicCertificate()
    {
        var key = await _service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken);

        key.KeyName.ShouldBe("eb-0197f2a49c1e7b3d8e553a7f0c2d9b41");
        _vault.CreatedName.ShouldBe(key.KeyName);
        key.PublicCertificatePem.ShouldStartWith("-----BEGIN CERTIFICATE-----");
        key.PublicCertificatePem.ShouldNotContain("PRIVATE KEY");
        Should.NotThrow(() => X509Certificate2.CreateFromPem(key.PublicCertificatePem));
    }

    [Fact]
    public async Task Import_PutsTheSameKeyInTheVaultNonExportable_AndWipesWhatItHeld()
    {
        var pem = Encoding.UTF8.GetBytes(_rsa.ExportPkcs8PrivateKeyPem());

        var key = await _service.ImportPemAsync(ConnectorId, pem, TestContext.Current.CancellationToken);

        _vault.ImportedName.ShouldBe(key.KeyName);
        _vault.Policy!.ContentType.ShouldBe(CertificateContentType.Pkcs12); // without it the real vault answers 400 BadParameter
        _vault.Policy.Exportable.ShouldBe(false);
        _vault.Policy!.Exportable.ShouldBe(false);
        _vault.Policy.LifetimeActions.ShouldBeEmpty();
        _vault.Policy.KeySize.ShouldBe(2048);

        // The vault received the key that was imported: its certificate carries the same public key, and so does the one returned.
        _vault.ImportedCertificate!.GetRSAPublicKey()!.ExportSubjectPublicKeyInfo().ShouldBe(_rsa.ExportSubjectPublicKeyInfo());
        X509Certificate2.CreateFromPem(key.PublicCertificatePem).GetRSAPublicKey()!
            .ExportSubjectPublicKeyInfo().ShouldBe(_rsa.ExportSubjectPublicKeyInfo());
        key.PublicCertificatePem.ShouldNotContain("PRIVATE KEY");

        pem.ShouldAllBe(b => b == 0);
        _vault.ImportedPkcs12!.ShouldAllBe(b => b == 0);
    }

    [Fact]
    public async Task Import_WhenTheVaultRefuses_StillWipesTheBuffer()
    {
        _vault.Failure = new RequestFailedException(403, "no");
        var pem = Encoding.UTF8.GetBytes(_rsa.ExportPkcs8PrivateKeyPem());

        await Should.ThrowAsync<ConnectorMisconfiguredException>(() => _service.ImportPemAsync(ConnectorId, pem, TestContext.Current.CancellationToken));

        pem.ShouldAllBe(b => b == 0);
    }

    [Fact]
    public async Task Import_ARsaKeyBelow2048Bits_IsRefusedAndWiped()
    {
        using var small = RSA.Create(1024);
        var pem = Encoding.UTF8.GetBytes(small.ExportPkcs8PrivateKeyPem());

        await Should.ThrowAsync<ArgumentException>(() => _service.ImportPemAsync(ConnectorId, pem, TestContext.Current.CancellationToken));

        _vault.ImportedName.ShouldBeNull();
        pem.ShouldAllBe(b => b == 0);
    }

    [Theory]
    [InlineData("not a pem")]
    [InlineData("")]
    public async Task Import_SomethingThatIsNotAPrivateKey_IsRefused(string text)
    {
        var pem = Encoding.UTF8.GetBytes(text);

        await Should.ThrowAsync<ArgumentException>(() => _service.ImportPemAsync(ConnectorId, pem, TestContext.Current.CancellationToken));

        _vault.ImportedName.ShouldBeNull();
    }

    [Fact]
    public async Task Import_APublicKeyPem_IsRefused()
    {
        var pem = Encoding.UTF8.GetBytes(_rsa.ExportSubjectPublicKeyInfoPem());

        await Should.ThrowAsync<ArgumentException>(() => _service.ImportPemAsync(ConnectorId, pem, TestContext.Current.CancellationToken));

        _vault.ImportedName.ShouldBeNull();
    }

    [Fact]
    public async Task Delete_RemovesTheNamedConnectorKey()
    {
        await _service.DeleteAsync("eb-0197f2a49c1e7b3d8e553a7f0c2d9b41", TestContext.Current.CancellationToken);

        _vault.Deleted.ShouldBe(["eb-0197f2a49c1e7b3d8e553a7f0c2d9b41"]);
    }

    [Fact]
    public async Task Delete_WhenTheKeyIsAlreadyGone_IsNotAnError()
    {
        _vault.Failure = new RequestFailedException(404, "not found");

        await Should.NotThrowAsync(() => _service.DeleteAsync("eb-abc", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("dataprotection")]
    [InlineData("eb-")]
    [InlineData("eb-../x")]
    [InlineData("eb-abc\n")]
    [InlineData("")]
    public async Task Delete_NeverTouchesAnythingThatIsNotAConnectorKey(string name)
    {
        await Should.ThrowAsync<ArgumentException>(() => _service.DeleteAsync(name, TestContext.Current.CancellationToken));

        _vault.Deleted.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task Create_WithoutPermission_IsAMisconfiguredConnector(int status)
    {
        _vault.Failure = new RequestFailedException(status, "forbidden secret detail");

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(() => _service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken));

        exception.Reason.ShouldBe("KEY_VAULT_FORBIDDEN");
        exception.Message.ShouldNotContain("secret");
    }

    [Fact]
    public async Task Create_WhenTheCallFailsAfterTheVaultMayHaveAcceptedIt_RemovesWhatMayBeThere()
    {
        _vault.Failure = new RequestFailedException(503, "busy");

        await Should.ThrowAsync<ProviderErrorException>(() => _service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken));

        // Deleted is only recorded when the (failing) fake lets the delete through: the attempt is what is checked.
        _vault.DeleteAttempts.ShouldBe(["eb-0197f2a49c1e7b3d8e553a7f0c2d9b41"]);
    }

    [Fact]
    public async Task Create_WhenTheCallIsCancelled_RemovesWhatMayBeThere()
    {
        _vault.Cancel = true;

        await Should.ThrowAsync<OperationCanceledException>(() => _service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken));

        _vault.DeleteAttempts.ShouldBe(["eb-0197f2a49c1e7b3d8e553a7f0c2d9b41"]);
    }

    [Theory]
    [InlineData(403)]
    [InlineData(409)]
    public async Task Create_WhenRefusedOrTheNameIsTaken_DeletesNothing(int status)
    {
        _vault.Failure = new RequestFailedException(status, "no");

        await Should.ThrowAsync<BankProviderException>(() => _service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken));

        // A conflict means a certificate with this name exists and is not ours to remove.
        _vault.DeleteAttempts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Create_WhenTheNameExists_IsAConflict()
    {
        _vault.Failure = new RequestFailedException(409, "conflict");

        var exception = await Should.ThrowAsync<ProviderErrorException>(() => _service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken));

        exception.Reason.ShouldBe("KEY_EXISTS");
    }

    [Fact]
    public async Task Unconfigured_SaysSoAndStillWipesTheKey()
    {
        var service = new UnconfiguredConnectorKeyService();
        var pem = Encoding.UTF8.GetBytes("secret");

        (await Should.ThrowAsync<ConnectorMisconfiguredException>(() => service.CreateKeyAsync(ConnectorId, TestContext.Current.CancellationToken)))
            .Reason.ShouldBe("KEY_VAULT_NOT_CONFIGURED");
        await Should.ThrowAsync<ConnectorMisconfiguredException>(() => service.ImportPemAsync(ConnectorId, pem, TestContext.Current.CancellationToken));
        pem.ShouldAllBe(b => b == 0);
    }
}
