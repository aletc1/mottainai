using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Abstractions;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Infrastructure.Security;

public sealed class HmacIbanHasher : IIbanHasher
{
    private readonly byte[] _key;

    public HmacIbanHasher(IOptions<IbanHashOptions> options) => _key = DecodeKey(options.Value.HmacKey);

    public IbanHash Hash(string iban) =>
        new(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(Iban.Normalise(iban))));

    /// <summary>Throws with a message that never includes the value.</summary>
    public static byte[] DecodeKey(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64))
        {
            throw new InvalidOperationException("Iban:HmacKey is not configured.");
        }

        var buffer = new byte[base64.Length];
        if (!Convert.TryFromBase64String(base64, buffer, out var written) || written < IbanHashOptions.MinimumKeyBytes)
        {
            throw new InvalidOperationException($"Iban:HmacKey must be base64 and at least {IbanHashOptions.MinimumKeyBytes} bytes.");
        }

        return buffer[..written];
    }
}
