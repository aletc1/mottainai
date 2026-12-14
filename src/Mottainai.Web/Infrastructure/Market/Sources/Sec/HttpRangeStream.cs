using System.Net;
using System.Net.Http.Headers;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources.Sec;

/// <summary>
/// A read-only, seekable stream over a file on a server that accepts <c>Range</c> requests: it keeps one block in memory and fetches the next only when asked past it. A zip archive can be read
/// entry by entry from it, so a 1.3 GiB bulk file never touches the disk of a container that has 2 GiB. A server that ignores <c>Range</c> is reported
/// (<c>range-not-supported</c>) so the caller can fall back, after checking free space.
/// </summary>
public sealed class HttpRangeStream : Stream
{
    private readonly HttpClient _http;
    private readonly Uri _uri;
    private readonly string _source;
    private readonly int _blockSize;
    private byte[] _block = [];
    private long _blockStart = -1;
    private int _blockLength;
    private long _position;

    private HttpRangeStream(HttpClient http, Uri uri, string source, int blockSize, long length)
    {
        (_http, _uri, _source, _blockSize, Length) = (http, uri, source, blockSize, length);
    }

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length { get; }

    public override long Position
    {
        get => _position;
        set => _position = value;
    }

    /// <summary>Opens the file by asking for its first byte: the answer says the size and whether ranges are honoured.</summary>
    public static async Task<HttpRangeStream> OpenAsync(HttpClient http, Uri uri, string source, int blockSize, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri) { Headers = { Range = new RangeHeaderValue(0, 0) } };
        using var response = await SendAsync(http, source, request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.PartialContent || response.Content.Headers.ContentRange?.Length is not { } length)
        {
            throw new MarketSourceException(source, "range-not-supported");
        }

        return new HttpRangeStream(http, uri, source, Math.Max(64 * 1024, blockSize), length);
    }

    public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count), CancellationToken.None).AsTask().GetAwaiter().GetResult();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_position >= Length || buffer.Length == 0)
        {
            return 0;
        }

        if (_blockStart < 0 || _position < _blockStart || _position >= _blockStart + _blockLength)
        {
            await FetchBlockAsync(_position, cancellationToken);
        }

        var offset = (int)(_position - _blockStart);
        var count = Math.Min(buffer.Length, _blockLength - offset);
        _block.AsMemory(offset, count).CopyTo(buffer);
        _position += count;

        return count;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        _position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            _ => Length + offset,
        };

        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private async Task FetchBlockAsync(long start, CancellationToken cancellationToken)
    {
        // A block begins where it is asked and runs a block's length, so a sequential reader reads each byte once and a reader that jumps back (the zip's directory at the end) fetches only what it needs.
        var end = Math.Min(Length - 1, start + _blockSize - 1);
        using var request = new HttpRequestMessage(HttpMethod.Get, _uri) { Headers = { Range = new RangeHeaderValue(start, end) } };
        using var response = await SendAsync(_http, _source, request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.PartialContent)
        {
            throw new MarketSourceException(_source, "range-not-supported");
        }

        var expected = (int)(end - start + 1);
        if (_block.Length < expected)
        {
            _block = new byte[_blockSize];
        }

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        var read = 0;
        while (read < expected)
        {
            var n = await body.ReadAsync(_block.AsMemory(read, expected - read), cancellationToken);
            if (n == 0)
            {
                break;
            }

            read += n;
        }

        (_blockStart, _blockLength) = (start, read);
        if (read == 0)
        {
            throw new MarketSourceException(_source, "network");
        }
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string source, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode != HttpStatusCode.PartialContent && MarketHttp.CodeFor(response.StatusCode) is { } code)
            {
                response.Dispose();
                throw new MarketSourceException(source, code);
            }

            return response;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new MarketSourceException(source, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MarketSourceException(source, "network");
        }
    }
}
