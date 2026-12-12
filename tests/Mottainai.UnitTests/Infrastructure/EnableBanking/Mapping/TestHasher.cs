using System.Text;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Security;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Mapping;

/// <summary>The real keyed hasher with a throwaway key.</summary>
internal static class TestHasher
{
    public static HmacIbanHasher Create(string key = "test-key-test-key-test-key-test-key!") =>
        new(Options.Create(new IbanHashOptions { HmacKey = Convert.ToBase64String(Encoding.UTF8.GetBytes(key)) }));
}
