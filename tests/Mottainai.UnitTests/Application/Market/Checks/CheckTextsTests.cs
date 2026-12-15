using System.Text.RegularExpressions;
using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.UnitTests.Application.Market.Checks;

public partial class CheckTextsTests
{
    [Fact]
    public void EveryCheckHasItsWhyItMatters_AndNothingElseDoes() =>
        CheckTexts.WhyItMatters.Keys.Order(StringComparer.Ordinal).ShouldBe(CheckKeys.All.Order(StringComparer.Ordinal));

    [Fact]
    public void EveryWhy_IsTwoSentences_AndEveryQuestionIsAsked()
    {
        foreach (var (key, text) in CheckTexts.WhyItMatters)
        {
            Regex.Count(text, @"[.](?:\s|$)").ShouldBe(2, key);
        }

        Enum.GetValues<CheckQuestion>().ShouldAllBe(q => CheckTexts.Questions[q].EndsWith('?'));
    }

    [Fact]
    public void NoTextOfTheChecks_UsesAWordOfAdvice()
    {
        foreach (var text in CheckTexts.WhyItMatters.Values.Concat(CheckTexts.Questions.Values))
        {
            Advice().IsMatch(text).ShouldBeFalse(text);
        }
    }

    [Fact]
    public void EveryKeyBelongsToOneOfTheFiveQuestions() =>
        CheckKeys.All.ShouldAllBe(k => Enum.IsDefined(CheckKeys.QuestionOf(k)));

    [GeneratedRegex(@"\bbuy(ing)?\b|\bsell(ing)?\b|recommend|\btarget\b|suitable|\bsignal\b|\bverdict\b|\bcompra|\bvende|recomendable|\bapta\b|\bseñal\b", RegexOptions.IgnoreCase)]
    private static partial Regex Advice();
}
