namespace Mottainai.Web.Application.Market.Official;

/// <summary>A company's accounts as the builder read them: every version of its last fiscal years (oldest year first, oldest version first), its public float and whether it reports in IFRS only.</summary>
public sealed record OfficialAccounts(IReadOnlyList<OfficialYearVersion> Versions, PublicFloat? PublicFloat, bool PendingIfrsMap)
{
    public static OfficialAccounts None { get; } = new([], null, false);

    /// <summary>The newest version of each fiscal year: what is current.</summary>
    public IReadOnlyList<OfficialYearVersion> Current =>
        [.. Versions.GroupBy(v => v.FiscalYear).Select(g => g.OrderBy(v => (v.FiledOn, v.Accession), PointInTime.KeyComparer).Last()).OrderBy(v => v.FiscalYear)];
}
