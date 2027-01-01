using System.Globalization;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Cards;

/// <summary>
/// The CaixaBank card export (docs/credit-cards.md): <c>Fecha | Establecimiento/concepto | Estado | Importe</c>, purchases positive. Anything it does not know is refused, never guessed. A debit
/// card export is refused too: its purchases are already in the account, and importing them would count them twice.
/// </summary>
public static class CaixaBankStatementParser
{
    private const int HeaderSearch = 10;
    private static readonly string[] Header = ["fecha", "establecimiento/concepto", "estado", "importe"];

    public static Result<IReadOnlyList<CardStatementRow>> Parse(IReadOnlyList<IReadOnlyList<object?>> sheet)
    {
        if (sheet.Take(HeaderSearch).SelectMany(r => r).OfType<string>().Any(c => TextNormalizer.Normalize(c).StartsWith("debito ", StringComparison.Ordinal)))
        {
            return Fail("debit-card-file");
        }

        if (sheet.Count == 0 || sheet[0].Count < Header.Length || !Header.Select((name, i) => TextNormalizer.Normalize(Text(sheet[0][i])) == name).All(ok => ok))
        {
            return Fail("unknown-card-file");
        }

        var rows = new List<CardStatementRow>();
        foreach (var cells in sheet.Skip(1))
        {
            if (cells.All(c => string.IsNullOrWhiteSpace(Text(c))))
            {
                continue;
            }

            // A line of 0,00 (a card check, a waived fee) moves no money: skipped, it must not cost the rest of the file.
            if (cells.Count >= Header.Length && cells[3] is 0d or 0m or 0)
            {
                continue;
            }

            if (cells.Count < Header.Length || Date(cells[0]) is not { } date || string.IsNullOrWhiteSpace(Text(cells[1])) || Amount(cells[3]) is not { } amount)
            {
                return Fail("unknown-card-file");
            }

            // Only "Resto" has been seen. Another state may be an authorisation still open or a movement that was cancelled, which a person must look at first.
            if (TextNormalizer.Normalize(Text(cells[2]).Trim()) != "resto")
            {
                return Fail("unknown-card-status");
            }

            rows.Add(new CardStatementRow(date, Text(cells[1]).Trim(), -amount));
        }

        return rows.Count == 0 ? Fail("empty-card-file") : Result.Ok<IReadOnlyList<CardStatementRow>>(rows);
    }

    private static Result<IReadOnlyList<CardStatementRow>> Fail(string code) => Result.Fail<IReadOnlyList<CardStatementRow>>(ErrorKind.Invalid, code);

    private static string Text(object? cell) => Convert.ToString(cell, CultureInfo.InvariantCulture) ?? "";

    private static DateOnly? Date(object? cell) => cell switch
    {
        DateTime value => DateOnly.FromDateTime(value),
        string text when DateOnly.TryParseExact(text.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) => date,
        _ => null,
    };

    /// <summary>A numeric cell only: a text would have to be read with a guessed decimal separator.</summary>
    private static decimal? Amount(object? cell) => cell switch
    {
        double value when double.IsFinite(value) && Math.Abs(value) < 10_000_000d => Math.Round((decimal)value, 2),
        decimal value => Math.Round(value, 2),
        int value => value,
        _ => null,
    };
}
