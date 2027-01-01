namespace Mottainai.Web.Application.Cards;

/// <summary>Reads the first sheet of a spreadsheet a bank exported, as cells. Nothing is stored.</summary>
public interface ICardStatementReader
{
    /// <summary>The rows of the first sheet, or null when the bytes are not a spreadsheet this app can read (or hold more than <paramref name="maxRows"/> rows).</summary>
    IReadOnlyList<IReadOnlyList<object?>>? Read(byte[] content, int maxRows);
}
