using System.Text;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using Mottainai.Web.Application.Cards;

namespace Mottainai.Web.Infrastructure.Cards;

/// <summary>Reads legacy <c>.xls</c> and <c>.xlsx</c> in memory.</summary>
public sealed class ExcelCardStatementReader : ICardStatementReader
{
    private const int MaxColumns = 20;

    // The legacy format stores text in a Windows code page (1252 for the Spanish banks).
    static ExcelCardStatementReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public IReadOnlyList<IReadOnlyList<object?>>? Read(byte[] content, int maxRows)
    {
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var reader = ExcelReaderFactory.CreateReader(stream);
            var rows = new List<IReadOnlyList<object?>>();
            while (reader.Read())
            {
                if (rows.Count >= maxRows || reader.FieldCount > MaxColumns)
                {
                    return null;
                }

                rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(reader.GetValue)]);
            }

            return rows;
        }
#pragma warning disable CA1031 // A file a person chose: whatever the parser throws on bad bytes means "not a statement", and none of it may be logged.
        catch (Exception exception) when (exception is ExcelReaderException or InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException or NotSupportedException or OverflowException)
#pragma warning restore CA1031
        {
            return null;
        }
    }
}
