using Mottainai.Web.Domain.Banking;

namespace Mottainai.UnitTests.Domain.Banking;

public class AuthorisationStateTests
{
    [Fact]
    public void Generate_GivesAnUnguessableStateAndItsHash_AndNeverTheSameTwice()
    {
        var (first, firstHash) = AuthorisationState.Generate();
        var (second, _) = AuthorisationState.Generate();

        first.Length.ShouldBe(AuthorisationState.Length);
        AuthorisationState.LooksValid(first).ShouldBeTrue();
        first.ShouldNotBe(second);
        AuthorisationState.Hash(first).ShouldBe(firstHash);
        firstHash.Length.ShouldBe(32);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void LooksValid_RefusesWhatCannotBeAState(string? state) => AuthorisationState.LooksValid(state).ShouldBeFalse();
}
