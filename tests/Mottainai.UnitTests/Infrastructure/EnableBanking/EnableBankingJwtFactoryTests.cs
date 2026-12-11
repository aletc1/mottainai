using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

public sealed class EnableBankingJwtFactoryTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private readonly TestKeys _keys = new();
    private readonly FixedTimeProvider _clock = new(Now);

    public void Dispose() => _keys.Dispose();

    [Fact]
    public void Create_BuildsTheDocumentedHeaderAndClaims()
    {
        var token = new EnableBankingJwtFactory(_clock).Create(App());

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
    }

    [Fact]
    public void Create_ExpiresWellInsideTheTwentyFourHourLimit()
    {
        var token = new EnableBankingJwtFactory(_clock).Create(App());

        var claims = JsonDocument.Parse(WebEncoders.Base64UrlDecode(token.Split('.')[1])).RootElement;
        var lifetime = TimeSpan.FromSeconds(claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64());

        lifetime.ShouldBe(EnableBankingJwtFactory.Lifetime);
        lifetime.ShouldBeLessThan(TimeSpan.FromHours(24));
    }

    [Fact]
    public void Create_SignatureVerifiesWithThePublicKey()
    {
        var token = new EnableBankingJwtFactory(_clock).Create(App());

        var parts = token.Split('.');
        var signed = Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}");
        var signature = WebEncoders.Base64UrlDecode(parts[2]);

        _keys.Rsa.VerifyData(signed, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).ShouldBeTrue();
    }

    [Fact]
    public void Create_ReusesTheTokenUntilItIsAboutToExpire()
    {
        var factory = new EnableBankingJwtFactory(_clock);
        var first = factory.Create(App());

        _clock.Advance(TimeSpan.FromMinutes(30));
        factory.Create(App()).ShouldBe(first);

        _clock.Advance(TimeSpan.FromMinutes(27));
        factory.Create(App()).ShouldNotBe(first);
    }

    private EnableBankingAppOptions App() => new()
    {
        Name = "test",
        AppId = "app-id-1",
        PrivateKeyPath = _keys.PrivateKeyPath,
        Environment = EnableBankingEnvironment.Sandbox,
    };
}
