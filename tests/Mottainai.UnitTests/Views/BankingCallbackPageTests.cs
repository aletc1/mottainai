using Mottainai.Web.Views;

namespace Mottainai.UnitTests.Views;

public class BankingCallbackPageTests
{
    [Fact]
    public void Render_ShowsEveryRow()
    {
        var html = BankingCallbackPage.Render([new("accounts", "3"), new("errors by code", "none")]);

        html.ShouldContain("<dt>accounts</dt><dd>3</dd>");
        html.ShouldContain("<dt>errors by code</dt><dd>none</dd>");
    }

    [Fact]
    public void Render_HtmlEncodesLabelsAndValues()
    {
        var html = BankingCallbackPage.Render([new("<b>label</b>", "<script>alert(1)</script>")]);

        html.ShouldNotContain("<script>alert(1)</script>");
        html.ShouldNotContain("<b>label</b>");
        html.ShouldContain("&lt;script&gt;alert(1)&lt;/script&gt;");
    }
}
