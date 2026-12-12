using System.Globalization;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>
/// The reference scenario of S8: a family pays a domestic worker and the social security contribution. Three years of monthly payments, two rules written by a person, a preview of each,
/// applied to the whole history, the yearly totals of "Housekeeping" split into Salary and Taxes, then one of the two applications undone.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public class HousekeepingScenarioTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    // A made-up IBAN that passes the check digits.
    private const string WorkerIban = "ES7921000813610123456789";
    private const string WorkerRule = $$$"""{"all":[{"field":"counterpartyIban","op":"equals","value":{"iban":"{{{WorkerIban}}}"}},{"field":"sign","op":"is","value":"debit"}]}""";

    // TGSS cannot be told apart by IBAN (the bank gives none): the text identifies it, as the payer's description for the domestic-employees contribution.
    private const string TaxesRule = """
        {"all":[
          {"field":"text","op":"regex","value":"\\b(TGSS|TESORERIA GENERAL|SEGURIDAD SOCIAL)\\b"},
          {"field":"description","op":"regex","value":"EMPLEAD[OA]S? (DE )?HOGAR|R\\.?E\\.?E\\.?H"},
          {"field":"sign","op":"is","value":"debit"}]}
        """;

    private static string Date(int year, int month, int day) => new DateOnly(year, month, day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<(int Salary, int Taxes)> SeedHistoryAsync()
    {
        int salary = 0, taxes = 0;
        foreach (var year in new[] { 2023, 2024, 2025 })
        {
            for (var month = 1; month <= 12; month++)
            {
                await H.AddTransactionAsync($"Transferencia a MARIA GARCIA {year}-{month}", -900m, Date(year, month, 28), counterparty: "MARIA GARCIA LOPEZ", iban: H.Hasher.Hash(WorkerIban));
                salary++;
                await H.AddTransactionAsync($"Compra Mercadona {year}-{month}", -62.40m, Date(year, month, 12));
                if (month % 3 == 1)
                {
                    await H.AddTransactionAsync($"TGSS COTIZACION EMPLEADOS HOGAR {year}-{month}", -250m, Date(year, month, 2));
                    taxes++;
                }
            }
        }

        // Decoys: a refund from the worker (credit), and the family's own business contribution that is not the domestic one.
        await H.AddTransactionAsync("Devolucion MARIA GARCIA", 50m, Date(2025, 5, 3), counterparty: "MARIA GARCIA LOPEZ", iban: H.Hasher.Hash(WorkerIban));
        await H.AddTransactionAsync("TGSS RETA AUTONOMOS", -310m, Date(2025, 2, 2));

        return (salary, taxes);
    }

    private static decimal Eur(IReadOnlyList<AmountTotalDto> totals) => totals.SingleOrDefault(t => t.Currency == "EUR")?.Total ?? 0m;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHousekeepingScenario_PreviewApplyYearlyTotalsAndUndo()
    {
        var (salaryCount, taxCount) = await SeedHistoryAsync();

        // 1. The nodes, by path: both levels are created.
        var salaryId = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var taxesId = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        var housekeeping = (await H.AskAsync(m => m.Send(new GetTree(TreeKind.Category, false), Ct))).Value!.Single(n => n.Path == "Housekeeping").Id;

        // 2. The rules: the IBAN of the worker, and the TGSS contribution. Priority below the defaults (1000+), so they win over the default TGSS rule.
        var salaryRule = await SaveRuleAsync("Housekeeping salary", WorkerRule, $$"""{"setCategory":"{{salaryId}}"}""", priority: 10);
        var taxesRule = await SaveRuleAsync("Housekeeping taxes", TaxesRule, $$"""{"setCategory":"{{taxesId}}"}""", priority: 11);
        (salaryRule.Conditions.GetRawText()).ShouldNotContain(WorkerIban); // the IBAN is stored as its hash only

        // 3. Preview both: they say what would change and change nothing.
        var before = await FingerprintAsync();
        var salaryPreview = (await H.AskAsync(m => m.Send(new PreviewRule(salaryRule.Id, salaryRule.Name, 10, true, salaryRule.Conditions, salaryRule.Actions, Ui), Ct))).Value!;
        var taxesPreview = (await H.AskAsync(m => m.Send(new PreviewRule(taxesRule.Id, taxesRule.Name, 11, true, taxesRule.Conditions, taxesRule.Actions, Ui), Ct))).Value!;
        salaryPreview.Errors.ShouldBeEmpty();
        taxesPreview.Errors.ShouldBeEmpty();
        (salaryPreview.Matched, salaryPreview.Changed).ShouldBe((salaryCount, salaryCount));
        (taxesPreview.Matched, taxesPreview.Changed).ShouldBe((taxCount, taxCount));
        (await FingerprintAsync()).ShouldBe(before);

        // 4. Apply both to the whole history, each as its own reviewed change set.
        var salarySet = await ApplyAsync((await ProposeAsync(salaryRule.Id)).Id);
        var taxesSet = await ApplyAsync((await ProposeAsync(taxesRule.Id)).Id);
        (salarySet.ItemCount, taxesSet.ItemCount).ShouldBe((salaryCount, taxCount));

        // 5. Housekeeping per year = Salary + Taxes, and the node's own total agrees with the parts.
        var years = (await H.AskAsync(m => m.Send(new GetNodeEvolution(new Web.Application.Classification.TotalsScope(TreeKind.Category, housekeeping, null, new DateOnly(2025, 12, 31), null, null), "year", true), Ct))).Value!;
        years.Buckets.Select(b => b.Period).ShouldBe(["2023", "2024", "2025"]);
        foreach (var year in years.Buckets)
        {
            var salaryTotal = Eur(year.Breakdown.Single(b => b.NodeId == salaryId).Totals);
            var taxesTotal = Eur(year.Breakdown.Single(b => b.NodeId == taxesId).Totals);
            (salaryTotal, taxesTotal).ShouldBe((-900m * 12, -250m * 4));
            Eur(year.Totals).ShouldBe(salaryTotal + taxesTotal);
        }

        // The decoys were left alone: the refund (a credit) and the other TGSS payment.
        var uncategorised = (await H.AskAsync(m => m.Send(new GetNodeSummary(new Web.Application.Classification.TotalsScope(TreeKind.Category, null, null, null, null, null)), Ct))).Value!.Breakdown.Single(b => b.Role == "Uncategorised");
        uncategorised.Totals.Single().Count.ShouldBe(36 + 2); // the 36 supermarket purchases and the two decoys

        // 6. Undo the taxes application: its movements go back, the salary stays.
        var undone = await UndoAsync(taxesSet.Id);
        (undone.Status, undone.SkippedCount).ShouldBe(("Undone", 0));
        var after = (await H.AskAsync(m => m.Send(new GetNodeSummary(new Web.Application.Classification.TotalsScope(TreeKind.Category, housekeeping, null, null, null, null)), Ct))).Value!;
        Eur(after.Totals).ShouldBe(-900m * 36);
        Eur(after.Breakdown.Single(b => b.NodeId == taxesId).Totals).ShouldBe(0m);

        // 7. Applying the rule again restores it: the proposal sees the rows as unclassified again.
        await ApplyAsync((await ProposeAsync(taxesRule.Id)).Id);
        Eur((await H.AskAsync(m => m.Send(new GetNodeSummary(new Web.Application.Classification.TotalsScope(TreeKind.Category, housekeeping, null, null, null, null)), Ct))).Value!.Totals).ShouldBe((-900m * 36) + (-250m * taxCount));
    }
}
