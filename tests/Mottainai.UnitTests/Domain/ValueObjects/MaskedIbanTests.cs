using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.UnitTests.Domain.ValueObjects;

public class MaskedIbanTests
{
    // The well-known documentation example, not a real account.
    private const string Spanish = "ES9121000418450200051332";

    [Fact]
    public void From_KeepsOnlyTheFirstAndLastFourCharacters()
    {
        MaskedIban.From(Spanish).Value.ShouldBe("ES91 **** **** **** 1332");
    }

    [Fact]
    public void From_IgnoresSpacesAndCase()
    {
        MaskedIban.From("es91 2100 0418 4502 0005 1332").Value.ShouldBe("ES91 **** **** **** 1332");
    }

    [Fact]
    public void From_DoesNotRevealTheLengthOfTheIban()
    {
        MaskedIban.From("DK5000400440116243").Value.ShouldBe("DK50 **** **** **** 6243");
    }

    [Fact]
    public void From_WithSomethingThatIsNotAnIban_Throws()
    {
        Should.Throw<ArgumentException>(() => MaskedIban.From("not an iban"));
    }

    [Fact]
    public void Parse_AcceptsWhatFromProduced_AndRejectsAFullIban()
    {
        MaskedIban.Parse(MaskedIban.From(Spanish).Value).Value.ShouldBe("ES91 **** **** **** 1332");
        Should.Throw<ArgumentException>(() => MaskedIban.Parse(Spanish));
    }
}
