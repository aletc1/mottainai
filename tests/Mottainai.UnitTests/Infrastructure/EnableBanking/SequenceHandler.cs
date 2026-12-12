using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

/// <summary>Answers with the given statuses in order (then the last one again), counting the calls; <c>retryAfter</c> goes on every non-success answer.</summary>
internal sealed class SequenceHandler(TimeSpan? retryAfter, params HttpStatusCode[] statuses) : HttpMessageHandler
{
    private int _requests;

    public SequenceHandler(params HttpStatusCode[] statuses)
        : this(null, statuses)
    {
    }

    public int Requests => _requests;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var index = Math.Min(Interlocked.Increment(ref _requests) - 1, statuses.Length - 1);
        var status = statuses[index];
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(status == HttpStatusCode.OK ? """{"balances":[]}""" : "{}", Encoding.UTF8, "application/json"),
        };
        if (status != HttpStatusCode.OK && retryAfter is { } wait)
        {
            response.Headers.RetryAfter = new RetryConditionHeaderValue(wait);
        }

        return Task.FromResult(response);
    }
}
