using System.Buffers;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Polly.Timeout;

namespace Mottainai.Web.Infrastructure.Market.Sources.Sec;

/// <summary>
/// The SEC's public data (INV-5). One client with its own pace (eight requests a second) and health record, an identifying agent from <c>Market:Sec:UserAgent</c>, GET only. Nothing here logs a URL
/// (a CIK is in it) and nothing carries the contact. Large documents are read into one rented buffer at a time, so a 30 MiB company never becomes a 30 MiB string.
/// </summary>
public sealed partial class SecFilingsSource(HttpClient http, IOptions<MarketOptions> options) : ISecFilingsSource
{
    private const int DefaultMaxBytes = 64 * 1024 * 1024;

    private SecOptions Sec => options.Value.Sec;

    public bool IsConfigured => Sec.IsConfigured;

    public async Task<IReadOnlyList<SecTicker>> GetTickersAsync(CancellationToken cancellationToken)
    {
        using var body = await GetAsync(new Uri($"{Sec.ArchivesBaseUrl}/files/company_tickers_exchange.json"), missingIsExpected: false, DefaultMaxBytes, cancellationToken)
            ?? throw new MarketSourceException(MarketSources.Sec, "not-found");

        return SecSubmissionsReader.ReadTickers(body.Memory);
    }

    public async Task<SecSubmission?> GetSubmissionAsync(string cik, CancellationToken cancellationToken)
    {
        using var body = await GetAsync(new Uri($"{Sec.DataBaseUrl}/submissions/CIK{Cik10(cik)}.json"), missingIsExpected: false, DefaultMaxBytes, cancellationToken);

        return body is null ? null : SecSubmissionsReader.Read(body.Memory);
    }

    public async Task<CompanyFacts?> GetCompanyFactsAsync(string cik, ConceptMap map, CancellationToken cancellationToken)
    {
        // A company with no XBRL facts has no document: that is an answer, not a failure.
        using var body = await GetAsync(new Uri($"{Sec.DataBaseUrl}/api/xbrl/companyfacts/CIK{Cik10(cik)}.json"), missingIsExpected: false, DefaultMaxBytes, cancellationToken);

        return body is null ? null : SecCompanyFactsReader.Read(body.Memory.Span, map);
    }

    public async Task<IReadOnlyList<SecIndexEntry>?> GetDailyIndexAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var quarter = (day.Month - 1) / 3 + 1;
        var uri = new Uri($"{Sec.ArchivesBaseUrl}/Archives/edgar/daily-index/{day.Year}/QTR{quarter}/form.{day:yyyyMMdd}.idx");
        using var body = await GetAsync(uri, missingIsExpected: true, DefaultMaxBytes, cancellationToken);
        if (body is null)
        {
            return null;
        }

        using var reader = new StreamReader(new MemoryStream(body.Buffer, 0, body.Length, writable: false), System.Text.Encoding.UTF8);

        return await SecDailyIndexParser.ParseAsync(reader, cancellationToken);
    }

    public async Task<string?> GetFilingDocumentAsync(string cik, string accession, string primaryDocument, CancellationToken cancellationToken)
    {
        // Both come from the SEC's own record, but they go into a path: only the characters those names are made of.
        if (!AccessionShape().IsMatch(accession) || !DocumentShape().IsMatch(primaryDocument))
        {
            return null;
        }

        var uri = new Uri($"{Sec.ArchivesBaseUrl}/Archives/edgar/data/{long.Parse(cik, System.Globalization.CultureInfo.InvariantCulture)}/{accession.Replace("-", string.Empty, StringComparison.Ordinal)}/{primaryDocument}");
        using var body = await GetAsync(uri, missingIsExpected: false, Sec.MaxDocumentBytes, cancellationToken);

        return body is null ? null : System.Text.Encoding.UTF8.GetString(body.Buffer, 0, body.Length);
    }

    public async Task<bool> ReadBulkCompanyFactsAsync(ConceptMap map, Func<string, bool> wanted, Func<string, CompanyFacts, Task<bool>> handler, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var uri = new Uri($"{Sec.ArchivesBaseUrl}/Archives/edgar/daily-index/xbrl/companyfacts.zip");
        string? temporary = null;
        try
        {
            Stream stream;
            try
            {
                stream = await HttpRangeStream.OpenAsync(http, uri, MarketSources.Sec, Sec.BulkBlockBytes, cancellationToken);
            }
            catch (MarketSourceException ex) when (ex.Code == "range-not-supported")
            {
                // The server stopped honouring ranges: the file is downloaded only if the disk can hold it with room to spare, and deleted afterwards.
                temporary = await DownloadAsync(uri, cancellationToken);
                stream = File.OpenRead(temporary);
            }

            await using (stream)
            {
                using var archive = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, entryNameEncoding: null, cancellationToken);
                foreach (var entry in archive.Entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (EntryName().Match(entry.Name) is not { Success: true } match || !wanted(match.Groups[1].Value))
                    {
                        continue;
                    }

                    if (entry.Length > Sec.MaxDocumentBytes)
                    {
                        continue;
                    }

                    var size = (int)entry.Length;
                    var buffer = ArrayPool<byte>.Shared.Rent(size);
                    try
                    {
                        await using (var entryStream = await entry.OpenAsync(cancellationToken))
                        {
                            await entryStream.ReadExactlyAsync(buffer.AsMemory(0, size), cancellationToken);
                        }

                        var facts = SecCompanyFactsReader.Read(buffer.AsSpan(0, size), map);
                        if (!await handler(match.Groups[1].Value, facts))
                        {
                            return false;
                        }
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                }

                return true;
            }
        }
        catch (InvalidDataException)
        {
            throw new MarketSourceException(MarketSources.Sec, "schema-changed");
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            throw new MarketSourceException(MarketSources.Sec, "network");
        }
        finally
        {
            if (temporary is not null)
            {
                File.Delete(temporary);
            }
        }
    }

    private async Task<string> DownloadAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (MarketHttp.CodeFor(response.StatusCode) is { } code)
        {
            throw new MarketSourceException(MarketSources.Sec, code);
        }

        var path = Path.Combine(Path.GetTempPath(), $"sec-{Guid.NewGuid():N}.zip");
        var needed = response.Content.Headers.ContentLength ?? 2L * 1024 * 1024 * 1024;
        var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path)) ?? "/").AvailableFreeSpace;
        if (free < needed + 256L * 1024 * 1024)
        {
            throw new MarketSourceException(MarketSources.Sec, "insufficient-disk");
        }

        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var file = File.Create(path);
            await body.CopyToAsync(file, cancellationToken);
        }
        catch
        {
            File.Delete(path);
            throw;
        }

        return path;
    }

    /// <summary>One GET into a rented buffer. A 404 is "no such file" (null); so is a 403 where the caller says a missing file is expected (the SEC answers 403 for a day with no index). Anywhere else a 403 is the SEC refusing us (rate or agent), and it stops the run.</summary>
    private async Task<Body?> GetAsync(Uri uri, bool missingIsExpected, int maxBytes, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Options.Set(MarketSourceHandler.MissingIsExpected, missingIsExpected);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound || (missingIsExpected && response.StatusCode == HttpStatusCode.Forbidden))
            {
                return null;
            }

            if (MarketHttp.CodeFor(response.StatusCode) is { } code)
            {
                throw new MarketSourceException(MarketSources.Sec, code);
            }

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new MarketSourceException(MarketSources.Sec, "too-large");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = ArrayPool<byte>.Shared.Rent((int)Math.Min(response.Content.Headers.ContentLength ?? 256 * 1024, maxBytes));
            var length = 0;
            try
            {
                while (true)
                {
                    if (length == buffer.Length)
                    {
                        if (buffer.Length >= maxBytes)
                        {
                            throw new MarketSourceException(MarketSources.Sec, "too-large");
                        }

                        var bigger = ArrayPool<byte>.Shared.Rent((int)Math.Min((long)buffer.Length * 2, maxBytes));
                        Buffer.BlockCopy(buffer, 0, bigger, 0, length);
                        ArrayPool<byte>.Shared.Return(buffer);
                        buffer = bigger;
                    }

                    var read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken);
                    if (read == 0)
                    {
                        break;
                    }

                    length += read;
                }
            }
            catch
            {
                ArrayPool<byte>.Shared.Return(buffer);
                throw;
            }

            return new Body(buffer, length);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new MarketSourceException(MarketSources.Sec, "network");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MarketSourceException(MarketSources.Sec, "network");
        }
        catch (TimeoutRejectedException)
        {
            throw new MarketSourceException(MarketSources.Sec, "timeout");
        }
    }

    private void EnsureConfigured()
    {
        if (!Sec.IsConfigured)
        {
            throw new MarketSourceException(MarketSources.Sec, "not-configured");
        }
    }

    private static string Cik10(string cik) => cik.Length == 10 && cik.All(char.IsAsciiDigit) ? cik : throw new MarketSourceException(MarketSources.Sec, "invalid-cik");

    [GeneratedRegex(@"^CIK(\d{10})\.json$", RegexOptions.CultureInvariant)]
    private static partial Regex EntryName();

    [GeneratedRegex(@"^\d{10}-\d{2}-\d{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex AccessionShape();

    [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,150}$", RegexOptions.CultureInvariant)]
    private static partial Regex DocumentShape();

    /// <summary>A rented buffer and the length read into it; returned to the pool when disposed.</summary>
    private sealed class Body(byte[] buffer, int length) : IDisposable
    {
        public byte[] Buffer { get; } = buffer;

        public int Length { get; } = length;

        public ReadOnlyMemory<byte> Memory => Buffer.AsMemory(0, Length);

        public void Dispose() => ArrayPool<byte>.Shared.Return(Buffer);
    }
}
