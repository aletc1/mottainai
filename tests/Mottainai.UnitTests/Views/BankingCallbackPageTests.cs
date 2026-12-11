using Mottainai.Web.Views;

namespace Mottainai.UnitTests.Views;

public class BankingCallbackPageTests
{
    [Fact]
    public void Render_ShowsTheReceivedValues()
    {
        var html = BankingCallbackPage.Render("abc123", "state-1", null);

        html.ShouldContain("""<dd id="code">abc123</dd>""");
        html.ShouldContain("""<dd id="state">state-1</dd>""");
        html.ShouldContain("""<dd id="error">(not provided)</dd>""");
    }

    [Fact]
    public void Render_HtmlEncodesValues()
    {
        var html = BankingCallbackPage.Render("<script>alert(1)</script>", "\"onmouseover=\"x", "a&b");

        html.ShouldNotContain("<script>alert(1)</script>");
        html.ShouldContain("&lt;script&gt;alert(1)&lt;/script&gt;");
        html.ShouldContain("a&amp;b");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Render_WhenValuesAreMissing_ShowsPlaceholders(string? value)
    {
        var html = BankingCallbackPage.Render(value, value, value);

        html.ShouldContain("(not provided)");
    }
}
