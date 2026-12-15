using System.Buffers;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary>A response body read into a rented buffer (so a few large reports never churn the heap) and the length read; the buffer goes back to the pool when this is disposed.</summary>
public sealed class PooledBody(byte[] buffer, int length) : IDisposable
{
    public int Length { get; } = length;

    public ReadOnlyMemory<byte> Memory => buffer.AsMemory(0, Length);

    public ReadOnlySpan<byte> Span => buffer.AsSpan(0, Length);

    public void Dispose() => ArrayPool<byte>.Shared.Return(buffer);

    /// <summary>Reads <paramref name="stream"/> to its end into a rented buffer that grows by doubling up to <paramref name="maxBytes"/>; a longer body is <c>too-large</c>.</summary>
    public static async Task<PooledBody> ReadAsync(Stream stream, long? contentLength, int maxBytes, string source, CancellationToken cancellationToken)
    {
        if (contentLength > maxBytes)
        {
            throw new Application.Market.MarketSourceException(source, "too-large");
        }

        var buffer = ArrayPool<byte>.Shared.Rent((int)Math.Min(contentLength ?? 256 * 1024, maxBytes));
        var length = 0;
        try
        {
            while (true)
            {
                if (length == buffer.Length)
                {
                    if (buffer.Length >= maxBytes)
                    {
                        throw new Application.Market.MarketSourceException(source, "too-large");
                    }

                    var bigger = ArrayPool<byte>.Shared.Rent((int)Math.Min((long)buffer.Length * 2, maxBytes));
                    Buffer.BlockCopy(buffer, 0, bigger, 0, length);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = bigger;
                }

                var read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken);
                if (read == 0)
                {
                    return new PooledBody(buffer, length);
                }

                length += read;
            }
        }
        catch
        {
            ArrayPool<byte>.Shared.Return(buffer);
            throw;
        }
    }
}
