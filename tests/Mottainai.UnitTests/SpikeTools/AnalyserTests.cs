using Mottainai.SpikeTools;

namespace Mottainai.UnitTests.SpikeTools;

public class AnalyserTests
{
    private readonly string _report = Analyser.Report([SyntheticDump.Create()], PrivateTerms.ForTests("s", SyntheticDump.HolderName));

    [Fact]
    public void Report_ShowsTheAggregates()
    {
        _report.ShouldContain("accounts in session: 1");
        _report.ShouldContain("CACC x1");
        _report.ShouldContain("CARD x1");
        _report.ShouldContain("history depth overall: earliest 2025-11-01, latest 2026-03-21");
        _report.ShouldContain("BOOK 28");
        _report.ShouldContain("explicit PDNG pass returned: 2");
        _report.ShouldContain("merchant_category_code");
        _report.ShouldContain("5411 x12");
        _report.ShouldContain("PSU_HEADER_INVALID x1");
    }

    [Fact]
    public void Report_ClassifiesTheKindsOfMovement()
    {
        _report.ShouldContain("CardPurchase");
        _report.ShouldContain("Bizum");
        _report.ShouldContain("OwnTransfer");
        _report.ShouldContain("SepaDebit");
    }

    [Fact]
    public void Report_ShowsTemplatesWithoutNumbersNamesOrRareText()
    {
        _report.ShouldContain("COMPRA TARJ. ###### <W>");
        _report.ShouldNotContain("MERCADONA MADRID");
        _report.ShouldContain("BIZUM <TEXT>");
        _report.ShouldNotContain("PANADERIA SECRETA");
    }

    [Fact]
    public void Report_NeverContainsPersonalOrBankData()
    {
        foreach (var secret in new[] { SyntheticDump.OwnIban, SyntheticDump.OtherOwnIban, SyntheticDump.ThirdPartyIban, SyntheticDump.CardNumber[..15], SyntheticDump.Phone,
                     "PEREZ", "LOPEZ", "GIL", "SOLER", SyntheticDump.LandlordName, "23.45", "61.90", "CALLE FALSA", "SECRET TOWN", "sess-abc-123" })
        {
            _report.ShouldNotContain(secret);
        }
    }

    [Fact]
    public void Report_ShapesBankDescriptionsInsteadOfPrintingThem()
    {
        _report.ShouldContain("TRF2/- TRANSF. <TEXT>");
        _report.ShouldContain("CARD/- OPERACION CARD");
    }

    [Fact]
    public void Report_WithoutDumps_SaysSo()
    {
        Analyser.Report([], PrivateTerms.ForTests("s")).ShouldContain("No dumps found");
    }
}
