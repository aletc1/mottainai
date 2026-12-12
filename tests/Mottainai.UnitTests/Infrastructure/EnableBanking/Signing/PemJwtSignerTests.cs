using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Signing;

public sealed class PemJwtSignerTests : IDisposable
{
    private readonly TestKeys _keys = new();

    public void Dispose() => _keys.Dispose();

    [Fact]
    public async Task Sign_WithTheAppsPemKey_ProducesAVerifiableSignature()
    {
        using var signer = CreateSigner(_keys.PrivateKeyPath);
        var digest = SHA256.HashData([1, 2, 3]);

        var signature = await signer.SignRs256Async("test", digest, TestContext.Current.CancellationToken);

        _keys.Rsa.VerifyHash(digest, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).ShouldBeTrue();
    }

    [Fact]
    public async Task Sign_ForAnUnknownApp_IsAMisconfiguredConnector()
    {
        using var signer = CreateSigner(_keys.PrivateKeyPath);

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(
            () => signer.SignRs256Async("other", new byte[32], TestContext.Current.CancellationToken));

        exception.Reason.ShouldStartWith("KEY_UNAVAILABLE");
    }

    [Fact]
    public async Task Sign_WithAMissingFile_IsAMisconfiguredConnectorAndDoesNotRevealThePath()
    {
        using var signer = CreateSigner("/nonexistent/secret-folder/key.pem");

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(
            () => signer.SignRs256Async("test", new byte[32], TestContext.Current.CancellationToken));

        exception.Reason.ShouldStartWith("KEY_UNAVAILABLE");
        exception.Message.ShouldNotContain("secret-folder");
    }

    private static PemJwtSigner CreateSigner(string path) => new(Options.Create(new EnableBankingOptions
    {
        Apps = [new EnableBankingAppOptions { Name = "test", AppId = "app", PrivateKeyPath = path }],
    }));
}
