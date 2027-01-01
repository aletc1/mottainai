using System.IO.Compression;
using System.Text;
using ExcelDataReader;
using Mottainai.Web.Application.Cards;

namespace Mottainai.Web.Infrastructure.Cards;

/// <summary>Reads legacy <c>.xls</c> and <c>.xlsx</c> in memory.</summary>
public sealed class ExcelCardStatementReader : ICardStatementReader
{
    private const int MaxColumns = 20;

    // An .xlsx is a zip that the parser expands in memory: a small upload must not become gigabytes.
    private const int MaxEntries = 200;
    private const int MaxExpandedBytes = 20 * 1024 * 1024;

    // The legacy format stores text in a Windows code page (1252 for the Spanish banks).
    static ExcelCardStatementReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public IReadOnlyList<IReadOnlyList<object?>>? Read(byte[] content, int maxRows)
    {
        try
        {
            // The reader is chosen here, never guessed by the library: guessing, it would open a compound file that wraps an encrypted .xlsx (with Excel's default password) and expand it unchecked.
            var zip = content is [(byte)'P', (byte)'K', ..];
            if (zip && !ExpandsWithinLimits(content))
            {
                return null;
            }

            using var stream = new MemoryStream(content, writable: false);
            using var reader = zip ? ExcelReaderFactory.CreateOpenXmlReader(stream) : ExcelReaderFactory.CreateBinaryReader(stream);
            // The width is known when the sheet opens, and each row is allocated that wide: refused before the first one is read.
            if (reader.FieldCount > MaxColumns)
            {
                return null;
            }

            var rows = new List<IReadOnlyList<object?>>();
            while (reader.Read())
            {
                if (rows.Count >= maxRows)
                {
                    return null;
                }

                rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(reader.GetValue)]);
            }

            return rows;
        }
#pragma warning disable CA1031 // A file a person chose: whatever the parser throws on bad bytes means "not a statement", and none of it may be logged.
        catch (Exception exception) when (exception is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    /// <summary>Counts the bytes each entry really produces: the sizes a zip declares are whatever its author wrote.</summary>
    private static bool ExpandsWithinLimits(byte[] content)
    {
        using var archive = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
        if (archive.Entries.Count > MaxEntries)
        {
            return false;
        }

        var buffer = new byte[64 * 1024];
        var total = 0L;
        foreach (var entry in archive.Entries)
        {
            using var expanded = entry.Open();
            int read;
            while ((read = expanded.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > MaxExpandedBytes)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
