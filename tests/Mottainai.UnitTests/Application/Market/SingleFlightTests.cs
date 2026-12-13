using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Application.Market;

public class SingleFlightTests
{
    [Fact]
    public async Task ConcurrentCallersOfOneKey_ShareOneFetch()
    {
        var flight = new SingleFlight<string, int>();
        var release = new TaskCompletionSource();
        var calls = 0;

        Task<int> Ask() => flight.RunAsync("k", async () =>
        {
            Interlocked.Increment(ref calls);
            await release.Task;

            return 42;
        });

        var tasks = Enumerable.Range(0, 10).Select(_ => Ask()).ToList();
        release.SetResult();

        (await Task.WhenAll(tasks)).ShouldAllBe(v => v == 42);
        calls.ShouldBe(1);
    }

    [Fact]
    public async Task DifferentKeys_AreIndependent()
    {
        var flight = new SingleFlight<string, string>();

        (await Task.WhenAll(flight.RunAsync("a", () => Task.FromResult("A")), flight.RunAsync("b", () => Task.FromResult("B")))).ShouldBe(["A", "B"]);
    }

    [Fact]
    public async Task AFailure_IsNotCached_TheNextCallerFetchesAgain()
    {
        var flight = new SingleFlight<string, int>();
        var calls = 0;

        await Should.ThrowAsync<InvalidOperationException>(() => flight.RunAsync("k", () => { calls++; throw new InvalidOperationException(); }));
        await WaitUntilIdleAsync(flight);

        (await flight.RunAsync("k", () => { calls++; return Task.FromResult(7); })).ShouldBe(7);
        calls.ShouldBe(2);
    }

    [Fact]
    public async Task AfterASuccess_ANewCallFetchesAgain_BecauseNothingIsCached()
    {
        var flight = new SingleFlight<string, int>();
        var calls = 0;

        await flight.RunAsync("k", () => Task.FromResult(++calls));
        await WaitUntilIdleAsync(flight);
        await flight.RunAsync("k", () => Task.FromResult(++calls));

        calls.ShouldBe(2);
    }

    // The entry is removed by a continuation on the finished task: give it a moment.
    private static async Task WaitUntilIdleAsync(SingleFlight<string, int> flight)
    {
        for (var i = 0; i < 50; i++)
        {
            var probe = 0;
            var task = flight.RunAsync("k", () => { probe++; return Task.FromResult(-1); });
            await task;
            if (probe == 1)
            {
                return;
            }

            await Task.Delay(10);
        }
    }
}
