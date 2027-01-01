using Mottainai.Web.Application.Cards;

namespace Mottainai.UnitTests.Application.Cards;

public class CaixaBankStatementParserTests
{
    private static readonly object?[] Header = ["Fecha", "Establecimiento/concepto", "Estado", "Importe"];

    private static string? Code(params object?[][] rows) => CaixaBankStatementParser.Parse([Header, .. rows]).Code;

    [Fact]
    public void WhatItDoesNotKnow_IsRefused_NeverGuessed()
    {
        Code(["01/02/2026", "Shop", "Pendiente", 1d]).ShouldBe("unknown-card-status");
        Code(["2026-02-01", "Shop", "Resto", 1d]).ShouldBe("unknown-card-file");
        Code(["01/02/2026", "Shop", "Resto", "1,50"]).ShouldBe("unknown-card-file");
        Code(["01/02/2026", "Shop", "Resto", 0d]).ShouldBe("unknown-card-file");
        Code().ShouldBe("empty-card-file");
        CaixaBankStatementParser.Parse([["Date", "Amount"]]).Code.ShouldBe("unknown-card-file");
        CaixaBankStatementParser.Parse([]).Code.ShouldBe("unknown-card-file");
    }

    [Fact]
    public void BlankLines_AreSkipped_AndAnAmountIsRoundedToCents()
    {
        var rows = CaixaBankStatementParser.Parse([Header, [null, null, null, null], ["01/02/2026", " Shop ", "Resto", 0.1d + 0.2d]]).Value!;

        rows.ShouldHaveSingleItem().ShouldBe(new CardStatementRow(new DateOnly(2026, 2, 1), "Shop", -0.3m));
    }
}
