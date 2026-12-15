using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Catalogue;

namespace Mottainai.IntegrationTests.Market;

public class CatalogueFrankfurtTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset AfterXetraClose = new(2026, 1, 14, 17, 10, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheCatalogue_IsTheUnionOfBothFiles_AndAnInstrumentIsFoundByItsSeedNameItsAliasesAndTheExchangeName()
    {
        var seed = new MarketSeed([], [], [new SeedName("XX0000000022", "SpaceX", ["Space Exploration Technologies"])]);
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose, seed);
        using var system = harness.AsSystem();
        harness.Xetra.Instruments.Add(new XetraInstrument("XX0000000001", "ACM", "ACME SA", "EUR", "CS"));
        harness.Frankfurt.Instruments.AddRange(
        [
            new XetraInstrument("XX0000000001", "ACM", "ACME SA (FRANKFURT)", "EUR", "CS", "XMAD"),
            new XetraInstrument("XX0000000021", "TTK", "TOKYO TABACO KK", "EUR", "CS", "XTKS"),
            new XetraInstrument("XX0000000022", "SPX", "SPACE EXPL.TECHS. CL.A", "EUR", "CS", "XNGS"),
        ]);

        await harness.Refresh.QueueAsync(MarketRunKind.Catalogue, "*", Ct);
        await harness.Processor.ProcessDueAsync(Ct);

        await using (var db = harness.NewContext())
        {
            var instruments = await db.MarketInstruments.OrderBy(i => i.Key).ToListAsync(Ct);
            instruments.Select(i => i.Key).ShouldBe(["XX0000000001", "XX0000000021", "XX0000000022"]);
            instruments.Single(i => i.Key == "XX0000000001").Name.ShouldBe("ACME SA");
            instruments.Single(i => i.Key == "XX0000000001").Currency.ShouldBe("EUR");
            instruments.Single(i => i.Key == "XX0000000021").Currency.ShouldBeNull();
            instruments.Single(i => i.Key == "XX0000000022").Name.ShouldBe("SpaceX");
            (await db.BrokerCatalog.CountAsync(Ct)).ShouldBe(3);
        }

        foreach (var term in new[] { "spacex", "space x", "exploration technologies", "space expl", "SPX", "XX0000000022" })
        {
            var found = await new SearchInstrumentsHandler(harness.NewContext(), harness.Clock, harness.Cache).Handle(new SearchInstruments(term, null, false, 1, 10), Ct);
            found.Value!.Items.Select(i => i.Key).ShouldBe(["XX0000000022"], term);
        }

        var tokyo = await new SearchInstrumentsHandler(harness.NewContext(), harness.Clock, harness.Cache).Handle(new SearchInstruments("tokyo", null, false, 1, 10), Ct);
        tokyo.Value!.Items.Select(i => i.Key).ShouldBe(["XX0000000021"]);
    }
}
