using System.Net;
using System.Text;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market.Sources;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class GleifIssuerLeiSourceTests
{
    private sealed class Handler(string json) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }

    [Theory]
    [InlineData("https://evil.example.test/file.zip")]
    [InlineData("https://gleif.org.evil.example.test/file.zip")]
    [InlineData("http://mapping.gleif.org/file.zip")]
    [InlineData("not a link")]
    public async Task ADownloadLinkThatIsNotHttpsOnAGleifHost_IsRefusedWithoutBeingFollowed(string link)
    {
        var handler = new Handler("""{"data":{"attributes":{"downloadLink":"LINK"}}}""".Replace("LINK", link, StringComparison.Ordinal));
        var source = new GleifIssuerLeiSource(new HttpClient(handler));

        var ex = await Should.ThrowAsync<MarketSourceException>(() => source.GetLeisAsync(new HashSet<string>(), TestContext.Current.CancellationToken));

        ex.Code.ShouldBe("schema-changed");
        handler.Calls.ShouldBe(1); // only the record itself was fetched
    }

    [Fact]
    public async Task TheFileRows_AreReducedToTheIsinsAsked()
    {
        using var reader = new StringReader("\"LEI\",\"ISIN\"\n\"AAAAAAAAAAAAAAAAAA01\",\"FR0000000001\"\n\"BBBBBBBBBBBBBBBBBB02\",\"FR0000000002\"\n\"SHORT\",\"FR0000000001\"\n");
        var found = new Dictionary<string, string>();

        await GleifIssuerLeiSource.ReadAsync(reader, new HashSet<string> { "FR0000000001" }, found, TestContext.Current.CancellationToken);

        found.ShouldBe(new Dictionary<string, string> { ["FR0000000001"] = "AAAAAAAAAAAAAAAAAA01" });
    }
}
