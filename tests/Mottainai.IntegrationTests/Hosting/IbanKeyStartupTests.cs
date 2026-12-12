using Microsoft.Extensions.Hosting;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Hosting;

/// <summary>The IBAN HMAC key is required: the application must not start without a valid one, rather than hash with nothing.</summary>
public class IbanKeyStartupTests
{
    [Theory]
    [InlineData("")]
    [InlineData("not-base64!")]
    [InlineData("AAAA")]
    [Trait("Category", "Integration")]
    public void Start_WithAMissingOrWeakKey_Fails_WithoutEchoingTheValue(string key)
    {
        using var factory = new MottainaiWebApplicationFactory(Environments.Production, MottainaiWebApplicationFactory.UnreachableConnectionString, ibanHmacKey: key);

        var exception = Should.Throw<Exception>(() => factory.CreateClient());

        exception.ToString().ShouldContain("Iban:HmacKey");
        if (key.Length > 0)
        {
            exception.ToString().ShouldNotContain(key);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Start_WithAValidKey_Succeeds()
    {
        using var factory = new MottainaiWebApplicationFactory(Environments.Production, MottainaiWebApplicationFactory.UnreachableConnectionString);

        Should.NotThrow(() => factory.CreateClient());
    }
}
