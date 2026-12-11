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
        var result = RawPayloadSanitizer.Sanitise($$"""{"remittance_information":["Transferencia a {{Full}} gracias","a ES91 2100 0418 4502 0005 1332 fin"]}""");

        result.ShouldNotContain("0418");
        result.ShouldContain("Transferencia a ES91 **** **** **** 1332 gracias");
        result.ShouldContain("a ES91 **** **** **** 1332 fin");
    }

    [Fact]
    public void Sanitise_LeavesTheRestOfThePayloadUntouched()
    {
        const string payload = """{"transaction_amount":{"currency":"EUR","amount":"12.50"},"entry_reference":"ABC123","n":3,"flag":true,"none":null,"list":[1,2]}""";

        RawPayloadSanitizer.Sanitise(payload).ShouldBe(payload);
    }
}
