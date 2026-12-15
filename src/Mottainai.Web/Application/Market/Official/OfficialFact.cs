namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// One reported value of one concept, with the filing that stated it. A duration has a <c>Start</c>; an instant does not. <c>Filed</c> and <c>Accession</c> say when the value became public:
/// a restated period is a second fact with a later filing. <c>DateBasis</c> says what <c>Filed</c> is: <c>filed</c> (an official filing date), <c>published</c> (a register states when the issuer published) or <c>date-added</c> (only when the register added it, a later and so conservative date).
/// </summary>
public sealed record OfficialFact(DateOnly? Start, DateOnly End, decimal Value, string Unit, string Accession, string Form, DateOnly Filed, string DateBasis = "filed")
{
    /// <summary>The order in which filings became public: the filing date, then the accession number (a later one in the same day is the later filing).</summary>
    public (DateOnly Filed, string Accession) Key => (Filed, Accession);

    public int? Days => Start is { } start ? End.DayNumber - start.DayNumber : null;
}
