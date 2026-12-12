using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging.Abstractions;
using Mottainai.UnitTests.Infrastructure.EnableBanking.Signing;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Keys;

public sealed class ConnectorKeyDiagnosticsTests : IDisposable
{
    private readonly RSA _vaultKey = RSA.Create(2048);

    public void Dispose() => _vaultKey.Dispose();

    [Fact]
    public async Task WhenEverythingWorks_ReportsEveryStep_AndDeletesTheKey()
    {
        var keys = new FakeKeys(_vaultKey);

        var result = await Run(keys, new RsaJwtSigner(_vaultKey));

        result.Created.ShouldBeTrue();
        result.JwtSigned.ShouldBeTrue();
        result.Verified.ShouldBeTrue();
        result.Deleted.ShouldBeTrue();
        result.Failure.ShouldBeNull();
        keys.Deleted.ShouldBe([keys.Created!]);
    }

    [Fact]
    public async Task WhenTheSignatureDoesNotMatchTheCertificate_SaysSo()
    {
        using var otherKey = RSA.Create(2048);

        var result = await Run(new FakeKeys(_vaultKey), new RsaJwtSigner(otherKey));

        result.JwtSigned.ShouldBeTrue();
        result.Verified.ShouldBeFalse();
        result.Failure.ShouldBe("SIGNATURE_DOES_NOT_VERIFY");
        result.Deleted.ShouldBeTrue();
    }

    [Fact]
    public async Task WhenTheKeyCannotBeCreated_NothingIsDeletedAndTheReasonIsGiven()
    {
        var keys = new FakeKeys(_vaultKey) { CreateFailure = new ConnectorMisconfiguredException(new BankErrorDetails("key.create", 403), "KEY_VAULT_FORBIDDEN") };

        var result = await Run(keys, new RsaJwtSigner(_vaultKey));

        result.Created.ShouldBeFalse();
        result.Deleted.ShouldBeFalse();
        result.Failure.ShouldBe("KEY_VAULT_FORBIDDEN");
        keys.Deleted.ShouldBeEmpty();
    }

    [Fact]
    public async Task WhenSigningFails_TheKeyIsStillDeleted()
    {
        var keys = new FakeKeys(_vaultKey);

        var result = await Run(keys, new FailingSigner(new ProviderErrorException(new BankErrorDetails("sign", 503), "KEY_VAULT_ERROR")));

        result.Created.ShouldBeTrue();
        result.JwtSigned.ShouldBeFalse();
        result.Failure.ShouldBe("KEY_VAULT_ERROR");
        result.Deleted.ShouldBeTrue();
        keys.Deleted.Count.ShouldBe(1);
    }

    [Fact]
    public async Task WhenDeletingFails_SaysThatToo()
    {
        var keys = new FakeKeys(_vaultKey) { DeleteFailure = new ProviderErrorException(new BankErrorDetails("key.delete", 500), "KEY_VAULT_ERROR") };

        var result = await Run(keys, new RsaJwtSigner(_vaultKey));

        result.Verified.ShouldBeTrue();
        result.Deleted.ShouldBeFalse();
        result.Failure.ShouldBe("DELETE_FAILED:KEY_VAULT_ERROR");
    }

    private static Task<ConnectorKeyDiagnosticResult> Run(FakeKeys keys, IJwtSigner signer) =>
        new ConnectorKeyDiagnostics(keys, signer, TimeProvider.System, NullLogger<ConnectorKeyDiagnostics>.Instance).RunAsync(TestContext.Current.CancellationToken);

    private sealed class FakeKeys(RSA key) : IConnectorKeyService
    {
        public string? Created { get; private set; }

        public List<string> Deleted { get; } = [];

        public Exception? CreateFailure { get; init; }

        public Exception? DeleteFailure { get; init; }

        public Task<ConnectorKey> CreateKeyAsync(Guid connectorId, CancellationToken ct)
        {
            if (CreateFailure is not null)
            {
                throw CreateFailure;
            }

            Created = ConnectorKeyNames.For(connectorId);
            var request = new CertificateRequest("CN=test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddYears(1));

            return Task.FromResult(new ConnectorKey(Created, certificate.ExportCertificatePem()));
        }

        public Task<ConnectorKey> ImportPemAsync(Guid connectorId, byte[] pemUtf8, CancellationToken ct) => throw new NotSupportedException();

        public Task DeleteAsync(string keyName, CancellationToken ct)
        {
            if (DeleteFailure is not null)
            {
                throw DeleteFailure;
            }

            Deleted.Add(keyName);

            return Task.CompletedTask;
        }
    }

    private sealed class FailingSigner(Exception failure) : IJwtSigner
    {
        public Task<byte[]> SignRs256Async(string keyReference, byte[] sha256Digest, CancellationToken ct) => throw failure;
    }
}
