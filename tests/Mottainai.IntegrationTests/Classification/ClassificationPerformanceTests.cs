using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>
/// Applying a rule over a family's whole history: 50,000 movements (about ten years of a busy household). The measurements go to the test output and to docs/classification.md; the assertion is a
/// generous bound so a slow CI machine does not make it flaky, and a real regression (something quadratic) still fails it.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ClassificationPerformanceTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private const int Rows = 50_000;
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(120);

    private static readonly string[] Merchants =
    [
        "MERCADONA", "CARREFOUR EXPRESS", "LIDL", "IBERDROLA CLIENTES", "ENDESA ENERGIA", "MOVISTAR", "VODAFONE", "MAPFRE SEGUROS", "AEAT MODELO 130", "TGSS COTIZACION",
        "AYUNTAMIENTO IBI", "CAFETERIA CENTRAL", "FARMACIA GARCIA", "GASOLINERA REPSOL", "NETFLIX", "AMAZON", "RESTAURANTE EL PINO", "DECATHLON", "ZARA", "PARKING CENTRO"
    ];

    private async Task SeedAsync()
    {
        using var tenant = H.Database.AsTenant(H.TenantId);
        var random = new Random(8);
        var eur = Currency.Of("EUR");
        for (var start = 0; start < Rows; start += 5_000)
        {
            await using var db = H.Database.NewContext();
            for (var i = start; i < start + 5_000; i++)
            {
                var date = new DateOnly(2016, 1, 1).AddDays(random.Next(0, 3_650));
                var amount = -Math.Round((decimal)(random.NextDouble() * 200) + 1m, 2);
                var transaction = TenantTestData.NewTransaction(H.AccountId, $"perf-{i}", amount, date, $"{Merchants[random.Next(Merchants.Length)]} {i}");
                transaction.Amount = new Money(amount, eur);
                transaction.CounterpartyName = i % 7 == 0 ? "MARIA GARCIA" : null;
                transaction.MovementType = MovementType.Unknown;
                db.Transactions.Add(transaction);
            }

            await db.SaveChangesAsync(Ct);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARuleOverFiftyThousandMovements_PreviewsAndAppliesWithinTheBound()
    {
        await SeedAsync();
        var housing = await CategoryIdAsync("utilities");
        var rule = await SaveRuleAsync("Energy", """{"any":[{"field":"text","op":"contains","value":"iberdrola"},{"field":"text","op":"regex","value":"\\bendesa\\b"}]}""", $$"""{"setCategory":"{{housing}}"}""");
        (await H.QueryAsync(db => db.Transactions.CountAsync(Ct))).ShouldBe(Rows);

        var watch = Stopwatch.StartNew();
        var preview = (await H.AskAsync(m => m.Send(new PreviewRule(rule.Id, rule.Name, 100, true, rule.Conditions, rule.Actions, Ui), Ct))).Value!;
        var previewTime = watch.Elapsed;

        watch.Restart();
        var draft = await ProposeAsync(rule.Id);
        var proposeTime = watch.Elapsed;
        watch.Restart();
        var applied = await ApplyAsync(draft.Id);
        var applyTime = watch.Elapsed;

        watch.Restart();
        var all = await H.AskAsync(m => m.Send(new ProposeApplyAllRules(Ui), Ct));
        var allTime = watch.Elapsed;
        all.IsSuccess.ShouldBeTrue(all.Code);

        watch.Restart();
        var allApplied = await ApplyAsync(all.Value!.Id);
        var allApplyTime = watch.Elapsed;
        watch.Restart();
        var allUndone = await UndoAsync(all.Value.Id);
        var allUndoTime = watch.Elapsed;
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"PERF rows={Rows} preview={previewTime.TotalSeconds:F1}s (matched {preview.Matched}) propose={proposeTime.TotalSeconds:F1}s apply={applyTime.TotalSeconds:F1}s ({applied.ItemCount} rows) "
            + $"run-all-propose={allTime.TotalSeconds:F1}s ({all.Value.ItemCount} rows) run-all-apply={allApplyTime.TotalSeconds:F1}s run-all-undo={allUndoTime.TotalSeconds:F1}s");

        preview.Scanned.ShouldBe(Rows);
        preview.Matched.ShouldBeGreaterThan(0);
        applied.ItemCount.ShouldBe(preview.Changed);
        previewTime.ShouldBeLessThan(Bound);
        (proposeTime + applyTime).ShouldBeLessThan(Bound);
        allTime.ShouldBeLessThan(Bound);
        allApplyTime.ShouldBeLessThan(Bound);
        allUndoTime.ShouldBeLessThan(Bound);
        (allApplied.Status, allApplied.SkippedCount, allUndone.Status, allUndone.SkippedCount).ShouldBe(("Applied", 0, "Undone", 0));
    }
}
