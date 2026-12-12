using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.UnitTests.Infrastructure.Authentication;

public class ReturnUrlTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/members")]
    [InlineData("/members?tab=invitations")]
    [InlineData("/account#providers")]
    public void ALocalPath_IsKept(string url) => ReturnUrl.Sanitize(url).ShouldBe(url);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("http://localhost/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("evil.example")]
    [InlineData("\\\\evil.example")]
    [InlineData("/ok\\evil")]
    [InlineData("/ok\nHeader: injected")]
    [InlineData("/ok\r\nSet-Cookie: x=y")]
    [InlineData("/\t/evil.example")]
    public void AnythingElse_BecomesTheRoot(string? url) => ReturnUrl.Sanitize(url).ShouldBe("/");

    [Fact]
    public void AnAbsurdlyLongUrl_BecomesTheRoot() => ReturnUrl.Sanitize("/" + new string('a', 5000)).ShouldBe("/");
}
