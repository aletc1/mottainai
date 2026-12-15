using System.Buffers;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary>A response body read into a rented buffer (so a few large reports never churn the heap) and the length read; the buffer goes back to the pool when this is disposed.</summary>
public sealed class PooledBody(byte[] buffer, int length) : IDisposable
{
    public byte[] Buffer { get; } = buffer;

    public int Length { get; } = length;

    public ReadOnlyMemory<byte> Memory => Buffer.AsMemory(0, Length);

    public ReadOnlySpan<byte> Span => Buffer.AsSpan(0, Length);

    public void Dispose() => ArrayPool<byte>.Shared.Return(Buffer);

    /// <summary>
    /// Reads <paramref name="stream"/> to its end into a rented buffer that grows by doubling; a body longer than <paramref name="maxBytes"/> is <c>too-large</c>. The size is counted by what was read, never by the
    /// length of the buffer (a rented buffer can be longer than asked for), and the buffer is never smaller than a page, so an empty or unannounced body cannot make the loop spin without room to read.
    /// </summary>
    public static async Task<PooledBody> ReadAsync(Stream stream, long? contentLength, int maxBytes, string source, CancellationToken cancellationToken)
    {
        if (contentLength > maxBytes)
        {
            throw new Application.Market.MarketSourceException(source, "too-large");
        }

        var buffer = ArrayPool<byte>.Shared.Rent((int)Math.Clamp(contentLength ?? 256 * 1024, MinimumBuffer, Math.Max(MinimumBuffer, maxBytes)));
        var length = 0;
        try
        {
            while (true)
            {
                if (length == buffer.Length)
                {
                    var bigger = ArrayPool<byte>.Shared.Rent((int)Math.Min((long)buffer.Length * 2, int.MaxValue / 2));
                    System.Buffer.BlockCopy(buffer, 0, bigger, 0, length);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = bigger;
                }

                var read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken);
                if (read == 0)
                {
                    return new PooledBody(buffer, length);
                }

                length += read;
                if (length > maxBytes)
                {
                    throw new Application.Market.MarketSourceException(source, "too-large");
                }
            }
        }
        catch
        {
            ArrayPool<byte>.Shared.Return(buffer);
            throw;
        }
    }

    private const int MinimumBuffer = 4096;
}
