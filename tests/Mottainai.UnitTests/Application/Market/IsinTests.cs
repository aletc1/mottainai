using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Application.Market;

public class IsinTests
{
    [Theory]
    [InlineData("JP3726800000")]
    [InlineData("US0378331005")]
    [InlineData("DE0007164600")]
    [InlineData("IE00B4L5Y983")]
    public void AValidIsin_PassesTheCheckDigit(string isin) => Isin.IsValid(isin).ShouldBeTrue();

    [Theory]
    [InlineData("JP3726800001")] // wrong check digit
    [InlineData("JP372680000")] // too short
    [InlineData("JP37268000000")] // too long
    [InlineData("jp3726800000")] // the caller normalises the case
    [InlineData("1P3726800000")] // the country is letters
    [InlineData("JP372680000X")] // the check digit is a digit
    [InlineData("JP37268 0000")]
    [InlineData("")]
    [InlineData(null)]
    public void ATypoOrAnotherShape_IsRefused(string? value) => Isin.IsValid(value).ShouldBeFalse();
}
