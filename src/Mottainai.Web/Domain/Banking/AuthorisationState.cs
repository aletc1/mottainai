using System.Security.Cryptography;
using System.Text;

namespace Mottainai.Web.Domain.Banking;

/// <summary>
/// The <c>state</c> of a bank authorisation: 256 random bits as base64url, sent to the bank and returned untouched in the redirect. The database keeps only <see cref="Hash"/>, so a leak
/// of it cannot be turned into a callback. SHA-256 is right because the input is high-entropy.
/// </summary>
public static class AuthorisationState
{
    public const int Length = 43;

    public static (string State, byte[] Hash) Generate()
    {
        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        return (state, Hash(state));
    }

    public static byte[] Hash(string state) => SHA256.HashData(Encoding.UTF8.GetBytes(state));

    /// <summary>Cheap shape check before touching the database: a truncated or tampered state is rejected without a lookup.</summary>
    public static bool LooksValid(string? state) => state is { Length: Length } && state.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
