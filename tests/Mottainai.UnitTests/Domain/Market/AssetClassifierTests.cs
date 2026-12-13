using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Domain.Market;

public class AssetClassifierTests
{
    private static AssetClassification Classify(string rawType, string? isin = null, string? sector = null, AssetClass? seed = null) =>
        AssetClassifier.Classify(new CatalogueFacts(rawType, isin, sector, seed));

    [Theory]
    [InlineData("Acción")]
    [InlineData("Accion")]
    [InlineData("stock")]
    [InlineData("CS")]
    public void Stock_FromEveryVocabulary(string raw) => Classify(raw).AssetClass.ShouldBe(AssetClass.Stock);

    [Theory]
    [InlineData("ETF", EtpKind.Etf)]
    [InlineData("ETC", EtpKind.Etc)]
    [InlineData("etn", EtpKind.Etn)]
    public void Etp_KeepsItsKind_ForTheMarkOnTheCard(string raw, EtpKind kind)
    {
        var result = Classify(raw);

        result.AssetClass.ShouldBe(AssetClass.Etp);
        result.EtpKind.ShouldBe(kind);
    }

    [Theory]
    [InlineData("Common Stock")]
    [InlineData("ETP")]
    public void OpenFigiTypes_AreUnderstood(string raw) =>
        Classify(raw).AssetClass.ShouldBe(raw == "ETP" ? AssetClass.Etp : AssetClass.Stock);

    [Fact]
    public void AnEtpFromOpenFigi_HasNoKindNobodyStated() => Classify("ETP").EtpKind.ShouldBeNull();

    [Theory]
    [InlineData("Cripto")]
    [InlineData("crypto")]
    public void Crypto(string raw) => Classify(raw).AssetClass.ShouldBe(AssetClass.Crypto);

    [Fact]
    public void Cash() => Classify("Cuenta").AssetClass.ShouldBe(AssetClass.Cash);

    [Fact]
    public void Underlying_WithAnXcIsin_IsACommodity() => Classify("Subyacente", isin: "XC0009655157").AssetClass.ShouldBe(AssetClass.Commodity);

    [Fact]
    public void Underlying_WithACommoditySector_IsACommodity() => Classify("Subyacente", isin: "ZZ0000000001", sector: "Materias primas").AssetClass.ShouldBe(AssetClass.Commodity);

    [Fact]
    public void Underlying_WithAnIndexSector_IsAnIndex() => Classify("Subyacente", isin: "DE0008469008", sector: "Índices").AssetClass.ShouldBe(AssetClass.Index);

    [Fact]
    public void AnUnknownUnderlying_GoesToOther_WithAnIssue_AndIsNeverGuessed()
    {
        var result = Classify("Subyacente", isin: "DE0008469008", sector: "Alemania");

        result.AssetClass.ShouldBe(AssetClass.Other);
        result.IssueCode.ShouldBe(AssetClassifier.UnknownUnderlying);
    }

    [Fact]
    public void AnUnknownRawType_GoesToOther_WithAnIssue()
    {
        var result = Classify("Bono");

        result.AssetClass.ShouldBe(AssetClass.Other);
        result.IssueCode.ShouldBe(AssetClassifier.UnknownRawType);
    }

    [Fact]
    public void ASeedClass_WinsOverEveryRule_AndSaysSo()
    {
        var result = Classify("Subyacente", isin: "DE0008469008", sector: "Alemania", seed: AssetClass.Index);

        result.AssetClass.ShouldBe(AssetClass.Index);
        result.Origin.ShouldBe(ClassOrigin.Seed);
        result.IssueCode.ShouldBeNull();
    }
}
