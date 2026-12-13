using Mottainai.Web.Infrastructure.Market.Sources;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class XetraLinkTests
{
    [Fact]
    public void TheCsvLink_IsFoundOnThePage_AndMadeAbsolute()
    {
        const string html = """<a href="/resource/blob/1/abc/data/t7-xetr-allTradableInstruments.csv">All tradable instruments</a>""";

        XetraInstrumentSource.FindCsvLink(html, "https://example.test/instruments")
            .ShouldBe("https://example.test/resource/blob/1/abc/data/t7-xetr-allTradableInstruments.csv");
    }

    [Fact]
    public void NoLink_IsNull() => XetraInstrumentSource.FindCsvLink("<html>nothing</html>", "https://example.test/instruments").ShouldBeNull();
}
