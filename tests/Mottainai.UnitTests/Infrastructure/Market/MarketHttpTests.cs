using System.Net;
using System.Text;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class MarketHttpTests
{
    private sealed class Answer(HttpStatusCode status, byte[] body, string contentType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(status) { Content = new ByteArrayContent(body) };
            response.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);

            return Task.FromResult(response);
        }
    }

    private static Task<string> ReadAsync(HttpStatusCode status, byte[] body, string contentType)
    {
        using var http = new HttpClient(new Answer(status, body, contentType));

        return MarketHttp.SendForReaderAsync(http, "test", new HttpRequestMessage(HttpMethod.Get, "https://example.test/a.csv"), async (reader, token) => (await reader.ReadToEndAsync(token)).Trim(), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TheBody_IsDecodedWithTheCharsetTheResponseDeclares() =>
        (await ReadAsync(HttpStatusCode.OK, Encoding.Latin1.GetBytes("MÜNCHENER RÜCK"), "text/csv; charset=ISO-8859-1")).ShouldBe("MÜNCHENER RÜCK");

    [Fact]
    public async Task WithoutACharset_OrWithAnUnknownOne_TheBodyIsUtf8()
    {
        (await ReadAsync(HttpStatusCode.OK, Encoding.UTF8.GetBytes("MÜNCHENER RÜCK"), "text/csv")).ShouldBe("MÜNCHENER RÜCK");
        (await ReadAsync(HttpStatusCode.OK, Encoding.UTF8.GetBytes("MÜNCHENER RÜCK"), "text/csv; charset=x-not-a-charset")).ShouldBe("MÜNCHENER RÜCK");
    }

    [Fact]
    public async Task AFailureStatus_IsATechnicalCode() =>
        (await Should.ThrowAsync<MarketSourceException>(() => ReadAsync(HttpStatusCode.Forbidden, [], "text/html"))).Code.ShouldBe("unauthorised");
}
