using Mottainai.Web.Application.Banking;

namespace Mottainai.UnitTests.Application.Banking;

public class RawPayloadSanitizerTests
{
    private const string Full = "ES9121000418450200051332";

    [Fact]
    public void Sanitise_MasksIbanProperties_WhateverTheirShape()
    {
        var result = RawPayloadSanitizer.Sanitise("""{"creditor_account":{"iban":"ES91 2100 0418 4502 0005 1332"},"debtor_account":{"iban":"1JST1HWY96QG3XL7N5"}}""");

        result.ShouldNotContain("2100");
        result.ShouldNotContain("1JST");
        result.ShouldContain("ES91 **** **** **** 1332");
        result.ShouldContain("\"iban\":\"****\"");
    }

    [Fact]
    public void Sanitise_MasksIbansInFreeText_WithAndWithoutSpaces()
    {
        var result = RawPayloadSanitizer.Sanitise($$"""{"remittance_information":["Transferencia a {{Full}} gracias","a ES91 2100 0418 4502 0005 1332 final"]}""");

        result.ShouldNotContain("0418");
        result.ShouldContain("Transferencia a ES91 **** **** **** ****");
        result.ShouldContain("a ES91 **** **** **** ****");
    }

    [Fact]
    public void Sanitise_LeavesTheRestOfThePayloadUntouched()
    {
        const string payload = """{"transaction_amount":{"currency":"EUR","amount":"12.50"},"entry_reference":"ABC123","n":3,"flag":true,"none":null,"list":[1,2]}""";

        RawPayloadSanitizer.Sanitise(payload).ShouldBe(payload);
    }

    [Theory]
    [InlineData("pago a es91 2100 0418 4502 0005 1332 ok")]
    [InlineData("pago a ES91-2100-0418-4502-0005-1332 ok")]
    [InlineData("pago a ES91.2100.0418.4502.0005.1332 ok")]
    [InlineData("pago a ES91\u00A02100\u00A00418\u00A04502\u00A00005\u00A01332 ok")]
    [InlineData("pago a ES9121000418450200051332")]
    [InlineData("(ES9121000418450200051332)")]
    [InlineData("IBAN:ES9121000418450200051332;")]
    [InlineData("TRASPASOES9121000418450200051332")]
    [InlineData("12ES9121000418450200051332")]
    [InlineData("ES9121000418450200051332CONCEPTOPAGOXX")]
    [InlineData("PAGO-ES91-2100-0418-4502-0005-1332REF")]
    public void Sanitise_MasksIbansWhateverTheCaseOrSeparator(string text)
    {
        var result = RawPayloadSanitizer.Sanitise($$"""{"remittance_information":["{{text}}"]}""");

        result.ShouldNotContain("0418");
        result.ShouldNotContain("2100");
        result.ShouldContain("ES91 **** **** **** ****");
    }

    [Fact]
    public void Sanitise_MasksTheIdentificationOfAnIbanScheme_AndAnyPropertyNamedLikeIban()
    {
        var result = RawPayloadSanitizer.Sanitise("""{"all_account_ids":[{"identification":"1JST1HWY96QG3XL7N5","scheme_name":"IBAN"},{"identification":"10658157881768","scheme_name":"BBAN"}],"creditorIban":"XX"}""");

        result.ShouldNotContain("1JST");
        result.ShouldContain("10658157881768");
        result.ShouldContain("\"creditorIban\":\"****\"");
    }
}
