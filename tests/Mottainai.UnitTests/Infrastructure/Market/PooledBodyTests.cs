using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class PooledBodyTests
{
    [Theory]
    [InlineData(0, 0L)]
    [InlineData(0, null)]
    [InlineData(10, 10L)]
    [InlineData(5_000, null)]
    [InlineData(300_000, 5L)]
    public async Task AnyBody_IsReadWhole_WhateverItsAnnouncedLength_IncludingNoneAtAll(int size, long? announced)
    {
        var bytes = Enumerable.Range(0, size).Select(i => (byte)(i % 251)).ToArray();
        using var body = await PooledBody.ReadAsync(new MemoryStream(bytes), announced, 1_000_000, "test", TestContext.Current.CancellationToken);

        body.Length.ShouldBe(size);
        body.Span.ToArray().ShouldBe(bytes);
    }

    [Fact]
    public async Task ABodyOverTheCeiling_IsTooLarge_ByWhatWasRead_NotByWhatWasAnnounced()
    {
        var tooBig = new byte[10_000];

        (await Should.ThrowAsync<MarketSourceException>(async () => await PooledBody.ReadAsync(new MemoryStream(tooBig), 100, 9_000, "test", TestContext.Current.CancellationToken))).Code.ShouldBe("too-large");
        (await Should.ThrowAsync<MarketSourceException>(async () => await PooledBody.ReadAsync(new MemoryStream(tooBig), 10_000, 9_000, "test", TestContext.Current.CancellationToken))).Code.ShouldBe("too-large");
        using var fits = await PooledBody.ReadAsync(new MemoryStream(tooBig), null, 10_000, "test", TestContext.Current.CancellationToken);
        fits.Length.ShouldBe(10_000);
    }
}
