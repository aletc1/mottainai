using System.Security.Claims;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.UnitTests.Infrastructure.Authentication;

public class ExternalIdentityReaderTests
{
    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "test"));

    [Fact]
    public void Google_IsIdentifiedBySub_NotByEmail()
    {
        var identity = ExternalIdentityReader.Read("google", Principal(("sub", "g-123"), ("email", "a@example.test"), ("email_verified", "true"), ("name", "Ana")));

        identity.ShouldNotBeNull();
        identity.Key.ShouldBe("g-123");
        identity.Email.ShouldBe("a@example.test");
        identity.EmailVerified.ShouldBeTrue();
    }

    [Fact]
    public void Google_WithoutSub_IsRefused() =>
        ExternalIdentityReader.Read("google", Principal(("email", "a@example.test"), ("email_verified", "true"))).ShouldBeNull();

    [Fact]
    public void Google_AnUnverifiedEmail_IsNotMarkedVerified() =>
        ExternalIdentityReader.Read("google", Principal(("sub", "g"), ("email", "a@example.test"), ("email_verified", "false")))!.EmailVerified.ShouldBeFalse();

    [Fact]
    public void Microsoft_IsIdentifiedByTidAndOid()
    {
        var identity = ExternalIdentityReader.Read("microsoft", Principal(
            ("tid", "11111111-2222-3333-4444-555555555555"), ("oid", "AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE"), ("sub", "pairwise"), ("email", "a@example.test")));

        identity.ShouldNotBeNull();
        identity.Key.ShouldBe("11111111-2222-3333-4444-555555555555:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        identity.MicrosoftTenantId.ShouldBe("11111111-2222-3333-4444-555555555555");
        identity.EmailVerified.ShouldBeFalse(); // Microsoft sends no verified flag
    }

    [Theory]
    [InlineData(null, "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")]
    [InlineData("11111111-2222-3333-4444-555555555555", null)]
    [InlineData("nope", "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")]
    public void Microsoft_NeedsBothTidAndOid(string? tid, string? oid)
    {
        var claims = new List<(string, string)>();
        if (tid is not null)
        {
            claims.Add(("tid", tid));
        }

        if (oid is not null)
        {
            claims.Add(("oid", oid));
        }

        ExternalIdentityReader.Read("microsoft", Principal(claims.ToArray())).ShouldBeNull();
    }

    [Fact]
    public void AnUnknownProvider_IsRefused() => ExternalIdentityReader.Read("github", Principal(("sub", "x"))).ShouldBeNull();
}
