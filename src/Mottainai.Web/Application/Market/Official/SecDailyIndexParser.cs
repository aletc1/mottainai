using System.Globalization;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// Reads an EDGAR <c>form.YYYYMMDD.idx</c> file: fixed-width columns (form type, company name, CIK, date filed, file name) after a header and a line of dashes. A line too short to hold the columns,
/// or whose CIK or date is not one, is skipped.
/// </summary>
public static class SecDailyIndexParser
{
    private const int FormEnd = 12;
    private const int CikStart = 74;
    private const int CikEnd = 86;
    private const int DateEnd = 98;

    public static async Task<IReadOnlyList<SecIndexEntry>> ParseAsync(TextReader reader, CancellationToken cancellationToken)
    {
        var entries = new List<SecIndexEntry>();
        var started = false;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (!started)
            {
                started = line.StartsWith("---", StringComparison.Ordinal);
                continue;
            }

            if (line.Length < DateEnd)
            {
                continue;
            }

            var cik = line[CikStart..CikEnd].Trim();
            if (cik.Length is 0 or > 10 || !cik.All(char.IsAsciiDigit) || !DateOnly.TryParseExact(line[CikEnd..DateEnd].Trim(), ["yyyy-MM-dd", "yyyyMMdd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var filed))
            {
                continue;
            }

            entries.Add(new SecIndexEntry(line[..FormEnd].Trim(), cik.PadLeft(10, '0'), filed));
        }

        return entries;
    }
}
