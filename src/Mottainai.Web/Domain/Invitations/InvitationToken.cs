using System.Security.Cryptography;
using System.Text;

namespace Mottainai.Web.Domain.Invitations;

/// <summary>
/// The secret in an invitation link: 256 random bits as base64url. It is shown once; the database keeps only <see cref="Hash"/>. SHA-256 (not a slow
/// password hash) is right here because the input is high-entropy, so there is nothing to brute-force.
/// </summary>
public static class InvitationToken
{
    public const int Bytes = 32;

    public static (string Token, byte[] Hash) Generate()
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(Bytes));
        return (token, Hash(token));
    }

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Cheap shape check before touching the database: a tampered or truncated token is rejected without a lookup.</summary>
    public static bool LooksValid(string? token) =>
        token is { Length: 43 } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
