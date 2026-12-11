using System.Text.Json.Nodes;
using Mottainai.SpikeTools;

namespace Mottainai.UnitTests.SpikeTools;

public class RemittanceTemplaterTests
{
    [Fact]
    public void Template_NeverKeepsARecurringName_EvenWhenItAppearsManyTimes()
    {
        var transactions = Enumerable.Range(0, 30).Select(_ => Transaction("PAGO ALQUILER LUCAS FERRER")).ToList();
        var templater = new RemittanceTemplater(transactions, []);

        templater.Template(transactions[0]).ShouldBe("PAGO <W>");
    }

    [Theory]
    [InlineData("BIZUM A FAVOR DE ANA", "BIZUM <TEXT>")]
    [InlineData("MOBILEPAY EMMA NIELSEN", "MOBILEPAY <TEXT>")]
    [InlineData("TRANSF. A FAVOR DE ANA", "TRANSF. <TEXT>")]
    [InlineData("TRANSFERENCIA DE ANA", "TRANSFERENCIA <TEXT>")]
    [InlineData("TRASP. CUENTA 12345678", "TRASP. <TEXT>")]
    [InlineData("COMPRA TARJ. 4539148803436467 BAR PEPE", "COMPRA TARJ. ###### <W>")]
    public void Template_DropsFreeTextAndShapesTheRest(string remittance, string expected)
    {
        var transaction = Transaction(remittance);

        new RemittanceTemplater([transaction], []).Template(transaction).ShouldBe(expected);
    }

    [Fact]
    public void Template_MasksOwnNamesAndTheCounterpartyName()
    {
        var transaction = Transaction("PAGO JOSE PEREZ A TIENDA LUNA", creditor: "TIENDA LUNA SL");

        new RemittanceTemplater([transaction], ["JOSE PEREZ"]).Template(transaction).ShouldBe("PAGO <NAME> A <NAME>");
    }

    [Fact]
    public void TemplateDescription_KeepsBankLabelsButWithholdsNamesSeenInTheDump()
    {
        var label = Transaction("x", description: "MerchantCardTransactions/Point-of-Sale(POS)Payment");
        var named = Transaction("y", creditor: "ANA SOLER", description: "TARJETA ANASOLER");
        var templater = new RemittanceTemplater([label, named], []);

        templater.TemplateDescription(label).ShouldBe("MERCHANTCARDTRANSACTIONS/POINT-OF-SALE(POS)PAYMENT");
        templater.TemplateDescription(named).ShouldBe("TARJETA <NAME>");
    }

    private static JsonObject Transaction(string remittance, string? creditor = null, string? description = null)
    {
        var transaction = new JsonObject { ["remittance_information"] = new JsonArray(remittance) };
        if (creditor is not null)
        {
            transaction["creditor"] = new JsonObject { ["name"] = creditor };
        }

        if (description is not null)
        {
            transaction["bank_transaction_code"] = new JsonObject { ["description"] = description };
        }

        return transaction;
    }
}
