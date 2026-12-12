using Azure;
using Azure.Security.KeyVault.Keys;
using Azure.Security.KeyVault.Keys.Cryptography;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Signing;

public class KeyVaultJwtSignerTests
{
    private static readonly byte[] Digest = new byte[32];

    [Fact]
    public async Task Sign_SendsOnlyTheDigestToTheKeyAndReturnsItsSignature()
    {
        var crypto = Substitute.For<CryptographyClient>();
        crypto.SignAsync(SignatureAlgorithm.RS256, Digest, Arg.Any<CancellationToken>())
            .Returns(Response.FromValue(CryptographyModelFactory.SignResult("kid", [9, 9], SignatureAlgorithm.RS256), Substitute.For<Response>()));
        var signer = new KeyVaultJwtSigner(_ => crypto);

        var signature = await signer.SignRs256Async("eb-1", Digest, TestContext.Current.CancellationToken);

        signature.ShouldBe([9, 9]);
    }

    [Theory]
    [InlineData("dataprotection")]
    [InlineData("iban-key")]
    [InlineData("")]
    [InlineData("../keys/eb-1")]
    public async Task Sign_NeverUsesAKeyThatIsNotAConnectorKey(string keyReference)
    {
        var created = 0;
        var signer = new KeyVaultJwtSigner(_ =>
        {
            created++;

            return Substitute.For<CryptographyClient>();
        });

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(() => signer.SignRs256Async(keyReference, Digest, TestContext.Current.CancellationToken));

        exception.Reason.ShouldBe("KEY_UNAVAILABLE");
        created.ShouldBe(0);
    }

    [Fact]
    public async Task Sign_CreatesOneClientPerKey()
    {
        var crypto = Substitute.For<CryptographyClient>();
        crypto.SignAsync(Arg.Any<SignatureAlgorithm>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Response.FromValue(CryptographyModelFactory.SignResult("kid", [1], SignatureAlgorithm.RS256), Substitute.For<Response>()));
        var created = new List<string>();
        var signer = new KeyVaultJwtSigner(name =>
        {
            created.Add(name);

            return crypto;
        });

        await signer.SignRs256Async("eb-1", Digest, TestContext.Current.CancellationToken);
        await signer.SignRs256Async("eb-1", Digest, TestContext.Current.CancellationToken);
        await signer.SignRs256Async("eb-2", Digest, TestContext.Current.CancellationToken);

        created.ShouldBe(["eb-1", "eb-2"]);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    public async Task Sign_WhenTheKeyCannotBeUsed_IsAMisconfiguredConnector(int status)
    {
        var crypto = Substitute.For<CryptographyClient>();
        crypto.SignAsync(Arg.Any<SignatureAlgorithm>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Throws(new RequestFailedException(status, "secret detail"));
        var signer = new KeyVaultJwtSigner(_ => crypto);

        var exception = await Should.ThrowAsync<ConnectorMisconfiguredException>(() => signer.SignRs256Async("eb-1", Digest, TestContext.Current.CancellationToken));

        exception.Reason.ShouldBe("KEY_UNAVAILABLE");
        exception.Details.HttpStatus.ShouldBe(status);
        exception.Message.ShouldNotContain("secret");
    }

    [Fact]
    public async Task Sign_WhenKeyVaultFails_IsAProviderError()
    {
        var crypto = Substitute.For<CryptographyClient>();
        crypto.SignAsync(Arg.Any<SignatureAlgorithm>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Throws(new RequestFailedException(503, "busy"));
        var signer = new KeyVaultJwtSigner(_ => crypto);

        var exception = await Should.ThrowAsync<ProviderErrorException>(() => signer.SignRs256Async("eb-1", Digest, TestContext.Current.CancellationToken));

        exception.Reason.ShouldBe("KEY_VAULT_ERROR");
    }
}
