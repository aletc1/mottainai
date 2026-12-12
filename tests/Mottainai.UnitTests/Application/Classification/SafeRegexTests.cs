using System.Diagnostics;
using Mottainai.Web.Application.Classification;
using static Mottainai.UnitTests.Application.Classification.RuleTestKit;

namespace Mottainai.UnitTests.Application.Classification;

public class SafeRegexTests
{
    [Theory]
    [InlineData("(?=a)a", "regex-unsupported")]
    [InlineData("(?<!a)b", "regex-unsupported")]
    [InlineData("(a)\\1", "regex-unsupported")]
    [InlineData("(?>a+)b", "regex-unsupported")]
    [InlineData("(unclosed", "regex-invalid")]
    [InlineData("[z-a]", "regex-invalid")]
    [InlineData("", "value-required")]
    public void ConstructsThatNeedBacktracking_AndBrokenPatterns_AreRefused(string pattern, string code)
    {
        SafeRegex.TryCreate(pattern, out var regex, out var error).ShouldBeFalse();

        regex.ShouldBeNull();
        error.ShouldBe(code);
    }

    [Fact]
    public void ALongPattern_IsRefused() =>
        SafeRegex.TryCreate(new string('a', SafeRegex.MaxPatternLength + 1), out _, out var error).ShouldBeFalse();

    [Fact]
    public void AClassicCatastrophicPattern_RunsInLinearTime_NotExponential()
    {
        SafeRegex.TryCreate("(a+)+$", out var regex, out _).ShouldBeTrue();
        var text = new string('a', 100_000) + "!";

        var watch = Stopwatch.StartNew();
        var matched = SafeRegex.IsMatch(regex!, text);
        watch.Stop();

        matched.ShouldBeFalse();
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
    }

    [Theory]
    [InlineData("^\\D+$", "sin numeros", true)]
    [InlineData("^\\D+$", "con 1 numero", false)]
    [InlineData("^\\S+$", "sinespacios", true)]
    [InlineData("^\\S+$", "con espacio", false)]
    [InlineData("^\\P{L}+$", "123 456", true)]
    public void UppercaseEscapes_KeepTheirMeaning_BecauseThePatternIsNotLowerCased(string pattern, string text, bool expected)
    {
        SafeRegex.TryCreate(pattern, out var regex, out _).ShouldBeTrue();

        SafeRegex.IsMatch(regex!, text).ShouldBe(expected);
    }

    [Fact]
    public void ThePatternIsMatchedIgnoringCaseAndAccents()
    {
        SafeRegex.TryCreate("NÓMINA", out var regex, out _).ShouldBeTrue();

        SafeRegex.IsMatch(regex!, "pago nomina marzo").ShouldBeTrue();
    }

    [Fact]
    public void ARegexConditionWithUnsupportedSyntax_IsAnErrorOnTheValue() =>
        Errors(One("description", "regex", "\"(?=a)a\"")).ShouldBe([new RuleError("/conditions/all/0/value", "regex-unsupported")]);
}
