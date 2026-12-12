using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Security;

namespace Mottainai.UnitTests.Infrastructure.Security;

public class HmacIbanHasherTests
{
    private const string Iban = "ES9121000418450200051332";

    // Throwaway keys that only exist in tests.
    private static readonly string KeyA = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private static readonly string KeyB = Convert.ToBase64String(Enumerable.Range(2, 32).Select(i => (byte)i).ToArray());

    private static HmacIbanHasher Create(string? key) => new(Options.Create(new IbanHashOptions { HmacKey = key }));

    [Fact]
    public void Hash_IsDeterministic_AndIgnoresSpacesAndCase()
    {
        var hasher = Create(KeyA);

        hasher.Hash(Iban).ShouldBe(hasher.Hash("es91 2100 0418 4502 0005 1332"));
    }

    [Fact]
    public void Hash_DependsOnTheKeyAndTheIban()
    {
        Create(KeyA).Hash(Iban).ShouldNotBe(Create(KeyB).Hash(Iban));
        Create(KeyA).Hash(Iban).ShouldNotBe(Create(KeyA).Hash("DK5000400440116243"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("AAAA")]
    public void Constructor_WithAMissingOrWeakKey_ThrowsWithoutEchoingIt(string? key)
    {
        var exception = Should.Throw<InvalidOperationException>(() => Create(key));

        if (!string.IsNullOrEmpty(key))
        {
            exception.Message.ShouldNotContain(key);
        }
    }
}
