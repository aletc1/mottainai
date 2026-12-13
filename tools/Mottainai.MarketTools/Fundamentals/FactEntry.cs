namespace Mottainai.MarketTools.Fundamentals;

/// <summary>One fact of a company, as the SEC (or a fixture) states it. <c>Filed</c> is the date the filing that carried it became public: the point-in-time key.</summary>
internal sealed record FactEntry(DateOnly? Start, DateOnly End, decimal Value, string Accession, string Form, string? Fp, int? Fy, DateOnly? Filed)
{
    public int? Days => Start is null ? null : End.DayNumber - Start.Value.DayNumber;

    public bool IsAnnualForm => Form.StartsWith("10-K", StringComparison.Ordinal) || Form.StartsWith("20-F", StringComparison.Ordinal) || Form.StartsWith("40-F", StringComparison.Ordinal) || Form == "ESEF";
}
