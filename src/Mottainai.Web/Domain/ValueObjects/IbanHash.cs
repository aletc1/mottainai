namespace Mottainai.Web.Domain.ValueObjects;

/// <summary>HMAC-SHA256 of a normalised IBAN. It lets two accounts or an internal transfer be matched without keeping the IBAN.</summary>
public readonly struct IbanHash : IEquatable<IbanHash>
{
    public const int Length = 32;

    private readonly byte[]? _bytes;

    public IbanHash(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Length)
        {
            throw new ArgumentException($"An IBAN hash is {Length} bytes.", nameof(bytes));
        }

        _bytes = bytes.ToArray();
    }

    public ReadOnlySpan<byte> AsSpan() => _bytes;

    /// <summary>Throws for <c>default(IbanHash)</c>: persisting an empty hash would write a row that can never be read back.</summary>
    public byte[] ToArray() => _bytes?.ToArray() ?? throw new InvalidOperationException("An IBAN hash was not initialised.");

    public bool Equals(IbanHash other) => AsSpan().SequenceEqual(other.AsSpan());

    public override bool Equals(object? obj) => obj is IbanHash other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.AddBytes(AsSpan());
        return hash.ToHashCode();
    }

    public static bool operator ==(IbanHash left, IbanHash right) => left.Equals(right);

    public static bool operator !=(IbanHash left, IbanHash right) => !left.Equals(right);

    // Deliberately opaque: a hash in a log line is still a stable identifier of a bank account.
    public override string ToString() => nameof(IbanHash);
}
