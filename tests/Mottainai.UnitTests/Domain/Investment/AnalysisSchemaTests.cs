using System.Text.Json;
using Mottainai.Web.Domain.Investment;

namespace Mottainai.UnitTests.Domain.Investment;

public class AnalysisSchemaTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private const string Valid = """{"summary":"A company.","performanceAndRisk":"Up 10 % in 2025 (to 31 Dec).","whatToWatch":"Debt."}""";

    [Fact]
    public void AValidAnalysis_IsAccepted_InTheDeclaredOrder_AndOptionalSectionsMayBeLeftOut()
    {
        var result = AnalysisSchema.Validate(Json("""{"whatToWatch":"Debt.","performanceAndRisk":"Up.","summary":"A company.","income":"No dividends."}"""));

        result.IsValid.ShouldBeTrue();
        result.Sections!.Keys.ShouldBe(["summary", "performanceAndRisk", "income", "whatToWatch"]);
    }

    [Theory]
    [InlineData("""{"performanceAndRisk":"x","whatToWatch":"x"}""", "summary")]
    [InlineData("""{"summary":"x","whatToWatch":"x"}""", "performanceAndRisk")]
    [InlineData("""{"summary":"x","performanceAndRisk":"x"}""", "whatToWatch")]
    [InlineData("""{"summary":"   ","performanceAndRisk":"x","whatToWatch":"x"}""", "summary")]
    [InlineData("""{"summary":null,"performanceAndRisk":"x","whatToWatch":"x"}""", "summary")]
    public void ARequiredSectionThatIsMissingOrEmpty_IsRefused_NamingIt(string json, string section)
    {
        var result = AnalysisSchema.Validate(Json(json));

        result.Code.ShouldBe("analysis-section-missing");
        result.Detail.ShouldBe(section);
    }

    [Theory]
    [InlineData("summary", 800)]
    [InlineData("performanceAndRisk", 1_500)]
    [InlineData("income", 600)]
    [InlineData("whatToWatch", 1_200)]
    [InlineData("openQuestions", 800)]
    public void ASectionOverItsLimit_IsRefused_AndOneAtTheLimitIsKept(string section, int limit)
    {
        string Body(int length) => JsonSerializer.Serialize(new Dictionary<string, string> { ["summary"] = "s", ["performanceAndRisk"] = "p", ["whatToWatch"] = "w", [section] = new string('x', length) });

        AnalysisSchema.Validate(Json(Body(limit))).IsValid.ShouldBeTrue();
        var over = AnalysisSchema.Validate(Json(Body(limit + 1)));
        over.Code.ShouldBe("analysis-section-too-long");
        over.Detail.ShouldBe(section);
    }

    [Theory]
    [InlineData("recommendation")]
    [InlineData("verdict")]
    [InlineData("Buy")]
    [InlineData("sell_signal")]
    [InlineData("targetPrice")]
    [InlineData("portfolioAllocation")]
    [InlineData("rating")]
    public void AVerdictLikeField_IsRefusedWithItsOwnCode(string field)
    {
        var result = AnalysisSchema.Validate(Json($$"""{"summary":"x","performanceAndRisk":"x","whatToWatch":"x","{{field}}":"Buy"}"""));

        result.Code.ShouldBe("analysis-verdict-field");
    }

    [Fact]
    public void AnUnknownField_IsRefused_AndOnlyASafeShortNameIsEchoed()
    {
        var result = AnalysisSchema.Validate(Json("""{"summary":"x","performanceAndRisk":"x","whatToWatch":"x","notes <script>alert(1)</script> and a very long extra name that goes on and on":"y"}"""));

        result.Code.ShouldBe("analysis-unknown-field");
        result.Detail!.Length.ShouldBeLessThanOrEqualTo(40);
        result.Detail.ShouldNotContain("<");
    }

    [Theory]
    [InlineData("""["summary"]""")]
    [InlineData("\"text\"")]
    [InlineData("null")]
    [InlineData("3")]
    public void SectionsThatAreNotAnObject_AreRefused(string json) => AnalysisSchema.Validate(Json(json)).Code.ShouldBe("analysis-invalid-sections");

    [Fact]
    public void ASectionThatIsNotText_IsRefused()
    {
        AnalysisSchema.Validate(Json("""{"summary":{"a":1},"performanceAndRisk":"x","whatToWatch":"x"}""")).Code.ShouldBe("analysis-section-invalid");
        AnalysisSchema.Validate(Json("""{"summary":12,"performanceAndRisk":"x","whatToWatch":"x"}""")).Code.ShouldBe("analysis-section-invalid");
    }

    [Theory]
    [InlineData("\\ud800")]
    [InlineData("\\udc00x")]
    [InlineData("a\\ud83d")]
    public void ALoneSurrogate_IsRefused_BecauseTheDatabaseWouldRefuseIt(string escaped)
    {
        var result = AnalysisSchema.Validate(Json("{\"summary\":\"" + escaped + "\",\"performanceAndRisk\":\"x\",\"whatToWatch\":\"x\"}"));

        result.Code.ShouldBe("analysis-section-invalid");
        result.Detail.ShouldBe("summary");
    }

    [Fact]
    public void AValidSurrogatePair_IsKept() =>
        AnalysisSchema.Validate(Json("{\"summary\":\"up \\ud83d\\udcc8\",\"performanceAndRisk\":\"x\",\"whatToWatch\":\"x\"}")).Sections!["summary"].ShouldBe("up \U0001F4C8");

    [Fact]
    public void ANulCharacter_IsRemoved_AndTextIsTrimmed()
    {
        var result = AnalysisSchema.Validate(Json("""{"summary":"  A\u0000B  ","performanceAndRisk":"x","whatToWatch":"x"}"""));

        result.Sections!["summary"].ShouldBe("AB");
    }

    [Theory]
    [InlineData("es", true)]
    [InlineData("en", true)]
    [InlineData("en-GB", true)]
    [InlineData("pt-BR", true)]
    [InlineData("", false)]
    [InlineData("e", false)]
    [InlineData("spanish", false)]
    [InlineData("es; DROP", false)]
    [InlineData("<b>", false)]
    [InlineData(null, false)]
    public void TheLanguageIsACode(string? language, bool valid) => AnalysisSchema.IsValidLanguage(language).ShouldBe(valid);

    [Fact]
    public void Version2_IsASupersetOfVersion1_AndRowsOfVersion1KeepReading()
    {
        AnalysisSchema.CurrentVersion.ShouldBe(2);
        // Everything valid before the checklist sections is valid now, in the same shape.
        AnalysisSchema.Validate(Json(Valid)).IsValid.ShouldBeTrue();
        AnalysisSchema.Sections.Take(5).Select(s => s.Name).ShouldBe(["summary", "performanceAndRisk", "income", "whatToWatch", "openQuestions"]);
        AnalysisSchema.Sections.Where(s => s.Required).Select(s => s.Name).ShouldBe(["summary", "performanceAndRisk", "whatToWatch"]);
    }

    [Fact]
    public void TheChecklistSections_AreOptional_KeepTheDeclaredOrder_AndEveryOneIsAPlainString()
    {
        var result = AnalysisSchema.Validate(Json("""{"risksMark":"concern","risks":"R.","moat":"M.","summary":"S.","performanceAndRisk":"P.","whatToWatch":"W.","businessModel":"B.","growthRunway":"G.","capitalAllocation":"C."}"""));

        result.IsValid.ShouldBeTrue();
        result.Sections!.Keys.ShouldBe(["summary", "performanceAndRisk", "whatToWatch", "businessModel", "moat", "growthRunway", "capitalAllocation", "risks", "risksMark"]);
        result.Sections.Values.ShouldAllBe(v => v.Length > 0);
    }

    [Theory]
    [InlineData("businessModel", 800)]
    [InlineData("moat", 800)]
    [InlineData("growthRunway", 800)]
    [InlineData("capitalAllocation", 800)]
    [InlineData("risks", 1_200)]
    public void AChecklistSectionOverItsLimit_IsRefused_AndOneAtTheLimitIsKept(string section, int limit)
    {
        string Body(int length) => JsonSerializer.Serialize(new Dictionary<string, string> { ["summary"] = "s", ["performanceAndRisk"] = "p", ["whatToWatch"] = "w", [section] = new string('x', length) });

        AnalysisSchema.Validate(Json(Body(limit))).IsValid.ShouldBeTrue();
        var over = AnalysisSchema.Validate(Json(Body(limit + 1)));
        over.Code.ShouldBe("analysis-section-too-long");
        over.Detail.ShouldBe(section);
    }

    [Theory]
    [InlineData("evidence")]
    [InlineData("concern")]
    [InlineData("unclear")]
    [InlineData("Evidence")]
    [InlineData(" CONCERN ")]
    public void AMark_IsOneOfThreeWords_InAnyCase_AndIsStoredInLowerCase(string mark)
    {
        var result = AnalysisSchema.Validate(Json($$"""{"summary":"s","performanceAndRisk":"p","whatToWatch":"w","moat":"m","moatMark":"{{mark}}"}"""));

        result.IsValid.ShouldBeTrue();
        result.Sections!["moatMark"].ShouldBe(mark.Trim().ToLowerInvariant());
    }

    [Theory]
    [InlineData("good")]
    [InlineData("buy")]
    [InlineData("evidence, concern")]
    [InlineData("")]
    [InlineData("10")]
    public void AMarkThatIsNotOneOfThem_IsRefused_NamingItsSection(string mark)
    {
        var result = AnalysisSchema.Validate(Json($$"""{"summary":"s","performanceAndRisk":"p","whatToWatch":"w","moat":"m","moatMark":"{{mark}}"}"""));

        result.Code.ShouldBe("analysis-mark-invalid");
        result.Detail.ShouldBe("moatMark");
    }

    [Theory]
    [InlineData("businessModelMark")]
    [InlineData("moatMark")]
    [InlineData("growthRunwayMark")]
    [InlineData("capitalAllocationMark")]
    [InlineData("risksMark")]
    public void AMark_NeedsItsOwnText(string mark)
    {
        var result = AnalysisSchema.Validate(Json($$"""{"summary":"s","performanceAndRisk":"p","whatToWatch":"w","{{mark}}":"evidence"}"""));

        result.Code.ShouldBe("analysis-mark-without-text");
        result.Detail.ShouldBe(mark);
    }

    [Fact]
    public void ANullMark_IsLeftOut_AndNoSectionNameReadsAsAVerdict()
    {
        AnalysisSchema.Validate(Json("""{"summary":"s","performanceAndRisk":"p","whatToWatch":"w","moat":"m","moatMark":null}""")).Sections!.ContainsKey("moatMark").ShouldBeFalse();
        // The names of the sections would be refused as unknown fields if they read as advice; none does.
        string[] words = ["recommend", "verdict", "buy", "sell", "hold", "target", "allocationadvice", "portfolio", "rating", "advice", "signal", "score"];
        AnalysisSchema.Sections.Select(s => s.Name.ToLowerInvariant()).ShouldAllBe(name => !words.Any(name.Contains));
    }

    [Fact]
    public void TheValidFixtureIsValid() => AnalysisSchema.Validate(Json(Valid)).IsValid.ShouldBeTrue();
}
