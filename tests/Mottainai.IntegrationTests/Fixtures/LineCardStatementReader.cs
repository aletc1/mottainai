using System.Globalization;
using System.Text;
using Mottainai.Web.Application.Cards;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// A statement written in place: one <c>dd/MM/yyyy;concept;amount</c> line per movement, with the amount as a CaixaBank file gives it (purchases positive). The real reader of spreadsheets has its
/// own tests; the parser and everything after it are the real ones.
/// </summary>
public sealed class LineCardStatementReader : ICardStatementReader
{
    public IReadOnlyList<IReadOnlyList<object?>>? Read(byte[] content, int maxRows) =>
    [
        ["Fecha", "Establecimiento/concepto", "Estado", "Importe"],
        .. Encoding.UTF8.GetString(content).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(';'))
            .Select(cells => (IReadOnlyList<object?>)[cells[0], cells[1], "Resto", double.Parse(cells[2], CultureInfo.InvariantCulture)]),
    ];
}
