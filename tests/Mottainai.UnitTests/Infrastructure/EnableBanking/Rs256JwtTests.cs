using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

public class Rs256JwtTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SigningInput_AtTheTwentyFourHourLimit_IsAccepted() =>
        Should.NotThrow(() => Rs256Jwt.SigningInput("app", Now, Now.AddHours(24)));

    [Theory]
    [InlineData(24 * 3600 + 1)]
    [InlineData(0)]
    [InlineData(-60)]
    public void SigningInput_OutsideTheAllowedLifetime_Throws(int seconds) =>
        Should.Throw<ArgumentOutOfRangeException>(() => Rs256Jwt.SigningInput("app", Now, Now.AddSeconds(seconds)));

    [Fact]
    public void SigningInput_WithoutAnApplicationId_Throws() =>
        Should.Throw<ArgumentException>(() => Rs256Jwt.SigningInput(" ", Now, Now.AddHours(1)));
}
