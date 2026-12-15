using Mottainai.Web.Application.Market.Official;

namespace Mottainai.UnitTests.Application.Market.Official;

public class EsefUrlsTests
{
    [Theory]
    [InlineData("/549300OVHNSX30L1AQ94/2025-12-31/ESEF/ES/0/549300OVHNSX30L1AQ94-2025-12-31-es.json")]
    [InlineData("/L/2025-12-31/ESEF/ES/0/a.html")]
    [InlineData("/x.json")]
    public void APlainPathOnTheRegistersHost_IsAccepted(string path) => EsefUrls.IsRegisterPath(path).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("@evil.example/x.html")]
    [InlineData("//evil.example/x.html")]
    [InlineData("https://evil.example/x.html")]
    [InlineData("/a/../b/x.json")]
    [InlineData("/./x.json")]
    [InlineData("/a/x.json?token=1")]
    [InlineData("/a/x.json#frag")]
    [InlineData("/a\\b/x.json")]
    [InlineData("/a b/x.json")]
    [InlineData("/a//b.json")]
    [InlineData("/a/%2e%2e/b.json")]
    [InlineData("x/y.json")]
    public void AnythingElse_IsRefused(string? path)
    {
        EsefUrls.IsRegisterPath(path).ShouldBeFalse();
        EsefUrls.OrNull(path).ShouldBeNull();
    }

    [Fact]
    public void AVeryLongPath_OrOneWithTooManySegments_IsRefused()
    {
        EsefUrls.IsRegisterPath("/" + new string('a', EsefUrls.MaxLength)).ShouldBeFalse();
        EsefUrls.IsRegisterPath("/" + string.Join('/', Enumerable.Repeat("a", 11))).ShouldBeFalse();
    }
}
