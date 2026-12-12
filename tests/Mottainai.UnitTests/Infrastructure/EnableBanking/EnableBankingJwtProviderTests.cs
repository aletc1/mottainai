using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Mottainai.UnitTests.Infrastructure.EnableBanking.Signing;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

public sealed class EnableBankingJwtProviderTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly BankConnector Connector = new("app-id-1", "key-1");

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly FixedTimeProvider _clock = new(Now);
    private readonly RsaJwtSigner _signer;
    private readonly EnableBankingJwtProvider _provider;

    public EnableBankingJwtProviderTests()
    {
        _signer = new RsaJwtSigner(_rsa);
        _provider = new EnableBankingJwtProvider(_signer, _clock);
    }

    public void Dispose() => _rsa.Dispose();

    [Fact]
    public async Task GetToken_BuildsTheDocumentedHeaderAndClaims()
    {
        var token = await _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken);

        var parts = token.Split('.');
        parts.Length.ShouldBe(3);
        var header = JsonDocument.Parse(WebEncoders.Base64UrlDecode(parts[0])).RootElement;
        var claims = JsonDocument.Parse(WebEncoders.Base64UrlDecode(parts[1])).RootElement;

        header.GetProperty("typ").GetString().ShouldBe("JWT");
        header.GetProperty("alg").GetString().ShouldBe("RS256");
        header.GetProperty("kid").GetString().ShouldBe("app-id-1");
        claims.GetProperty("iss").GetString().ShouldBe("enablebanking.com");
        claims.GetProperty("aud").GetString().ShouldBe("api.enablebanking.com");
        claims.GetProperty("iat").GetInt64().ShouldBe(Now.ToUnixTimeSeconds());
        claims.GetProperty("exp").GetInt64().ShouldBe((Now + EnableBankingJwtProvider.Lifetime).ToUnixTimeSeconds());
        _signer.LastKeyReference.ShouldBe("key-1");
    }

    [Fact]
    public async Task GetToken_SignatureVerifiesWithThePublicKey()
    {
        var token = await _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken);

        var parts = token.Split('.');
        var signed = Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}");

        _rsa.VerifyData(signed, WebEncoders.Base64UrlDecode(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).ShouldBeTrue();
    }

    [Fact]
    public async Task GetToken_ReusesTheTokenUntilItIsAboutToExpire()
    {
        var first = await _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken);

        _clock.Advance(TimeSpan.FromMinutes(30));
        (await _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken)).ShouldBe(first);
        _signer.Calls.ShouldBe(1);

        _clock.Advance(TimeSpan.FromMinutes(26)); // 4 minutes left: inside the renewal margin
        (await _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken)).ShouldNotBe(first);
        _signer.Calls.ShouldBe(2);
    }

    [Fact]
    public async Task GetToken_KeepsOneTokenPerConnector()
    {
        await _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken);
        await _provider.GetTokenAsync(new BankConnector("app-id-2", "key-2"), TestContext.Current.CancellationToken);
        await _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken);

        _signer.Calls.ShouldBe(2);
    }

    [Fact]
    public async Task GetToken_ConcurrentCallersShareOneSigning()
    {
        var tokens = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => _provider.GetTokenAsync(Connector, TestContext.Current.CancellationToken).AsTask()));

        tokens.Distinct().Count().ShouldBe(1);
        _signer.Calls.ShouldBe(1);
    }
}
