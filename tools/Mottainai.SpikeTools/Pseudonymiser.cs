using System.Security.Cryptography;
using System.Text;

namespace Mottainai.SpikeTools;

/// <summary>
/// Keyed, deterministic replacement of identifiers: the same input always gives the same fake (so references between
/// files still match) but the fake cannot be reversed without the local salt. The shape is kept: a UUID stays a UUID,
/// digits stay digits of the same length, hex stays hex.
/// </summary>
public sealed class Pseudonymiser(string salt)
{
    private readonly byte[] _key = Encoding.UTF8.GetBytes(salt);

    public string Map(string value)
    {
        if (value.Length == 0)
        {
            return value;
        }

        if (Guid.TryParseExact(value, "D", out _))
        {
            var hex = Hex(value, 32);
            return $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}";
        }

        if (value.All(char.IsAsciiDigit))
        {
            return Digits(value, firstDigitRange: 1, 5);
        }

        if (value.All(char.IsAsciiHexDigit))
        {
            return Hex(value, value.Length);
        }

        return Alphanumeric(value);
    }

    /// <summary>Replaces each digit of a long run, keeping separators and masks. The first digit is 0 so no phone or PAN shape survives.</summary>
    public string MapDigitRun(string run)
    {
        var bytes = Bytes(run, run.Length);
        var builder = new StringBuilder(run.Length);
        var index = 0;
        foreach (var c in run)
        {
            builder.Append(char.IsAsciiDigit(c) ? (char)('0' + (bytes[index] % 10)) : c);
            index++;
        }

        var result = builder.ToString();
        var firstDigit = result.IndexOf(result.First(char.IsAsciiDigit));
        result = result[..firstDigit] + '0' + result[(firstDigit + 1)..];

        return AvoidLuhn(result);
    }

    /// <summary>A stable index in <c>[0, max)</c> for a value, used to pick fake names and perturbation factors.</summary>
    public int Index(string value, int max) => (int)(BitConverter.ToUInt32(Bytes(value, 4), 0) % (uint)max);

    private string Digits(string value, int firstDigitRange, int firstDigitSpan)
    {
        var bytes = Bytes(value, value.Length);
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            builder.Append(i == 0 ? (char)('0' + firstDigitRange + (bytes[0] % firstDigitSpan)) : (char)('0' + (bytes[i] % 10)));
        }

        return AvoidLuhn(builder.ToString());
    }

    private static string AvoidLuhn(string text)
    {
        var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is < 13 or > 19 || !Luhn.IsValid(digits))
        {
            return text;
        }

        var last = text.LastIndexOf(text.Last(char.IsAsciiDigit));

        return text[..last] + (char)('0' + (((text[last] - '0') + 1) % 10)) + text[(last + 1)..];
    }

    private string Hex(string value, int length) => Convert.ToHexString(Bytes(value, (length + 1) / 2))[..length].ToLowerInvariant();

    private string Alphanumeric(string value)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ0123456789";
        var bytes = Bytes(value, value.Length);
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            builder.Append(char.IsAsciiLetterOrDigit(value[i]) ? alphabet[bytes[i] % alphabet.Length] : value[i]);
        }

        return builder.ToString();
    }

    /// <summary>HMAC-SHA256 stretched with a counter until there are enough bytes.</summary>
    private byte[] Bytes(string value, int length)
    {
        var result = new List<byte>(length);
        for (var counter = 0; result.Count < length; counter++)
        {
            result.AddRange(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{counter}:{value}")));
        }

        return [.. result.Take(length)];
    }
}
