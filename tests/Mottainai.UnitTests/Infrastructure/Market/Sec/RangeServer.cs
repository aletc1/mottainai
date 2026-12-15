using System.Net;
using System.Net.Http.Headers;

namespace Mottainai.UnitTests.Infrastructure.Market.Sec;

/// <summary>A fake file server: it answers a <c>Range</c> request with the bytes asked (or the whole file when it is told to ignore ranges), and counts the requests.</summary>
internal sealed class RangeServer(byte[] file, bool honourRanges = true) : HttpMessageHandler
{
    public int Requests { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        if (request.Headers.Range?.Ranges.FirstOrDefault() is not { } range || !honourRanges)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(file) });
        }

        var from = (int)(range.From ?? 0);
        var to = (int)Math.Min(range.To ?? file.Length - 1, file.Length - 1);
        var content = new ByteArrayContent(file, from, to - from + 1);
        content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, file.Length);

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = content });
    }
}
