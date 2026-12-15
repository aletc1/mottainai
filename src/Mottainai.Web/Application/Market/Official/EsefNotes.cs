namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// The tagged notes of an ESEF report that are stored as named sections for Claude (INV-5 part B). The concepts are the standard <c>ifrs-full</c> text blocks that INV-3 found in most reports; the key
/// and the label are the application's, never read from the report. The management report (business model, outlook) is not tagged in ESEF, so no section promises it. Not guessed: every concept
/// below was seen in a real report.
/// </summary>
public static class EsefNotes
{
    /// <summary>A section is cut here, in characters of plain text, so one very long note cannot fill the database.</summary>
    public const int MaxSectionChars = 120_000;

    /// <summary>All the sections of one report together.</summary>
    public const int MaxReportChars = 600_000;

    /// <summary>A note whose HTML is larger than this is left out (it is not cut, since half of a table is worse than none).</summary>
    public const int MaxHtmlChars = 2_500_000;

    public sealed record Note(string Key, string Label);

    public static IReadOnlyDictionary<string, Note> ByConcept { get; } = new Dictionary<string, Note>(StringComparer.Ordinal)
    {
        ["ifrs-full:DescriptionOfNatureOfEntitysOperationsAndPrincipalActivities"] = new("activities", "Nature of operations and principal activities"),
        ["ifrs-full:DisclosureOfFinancialRiskManagementExplanatory"] = new("risk-management", "Financial risk management"),
        ["ifrs-full:DisclosureOfCreditRiskExplanatory"] = new("credit-risk", "Credit risk"),
        ["ifrs-full:DisclosureOfLiquidityRiskExplanatory"] = new("liquidity-risk", "Liquidity risk"),
        ["ifrs-full:DisclosureOfEntitysReportableSegmentsExplanatory"] = new("segments", "Reportable segments"),
        ["ifrs-full:DisclosureOfRevenueExplanatory"] = new("revenue", "Revenue"),
        ["ifrs-full:DisclosureOfEarningsPerShareExplanatory"] = new("earnings-per-share", "Earnings per share"),
        ["ifrs-full:DisclosureOfBorrowingsExplanatory"] = new("borrowings", "Borrowings"),
        ["ifrs-full:DisclosureOfProvisionsExplanatory"] = new("provisions", "Provisions"),
        ["ifrs-full:DisclosureOfCommitmentsAndContingentLiabilitiesExplanatory"] = new("contingencies", "Commitments and contingent liabilities"),
        ["ifrs-full:DisclosureOfContingentLiabilitiesExplanatory"] = new("contingent-liabilities", "Contingent liabilities"),
        ["ifrs-full:DisclosureOfEventsAfterReportingPeriodExplanatory"] = new("events-after-period", "Events after the reporting period"),
        ["ifrs-full:DisclosureOfDividendsExplanatory"] = new("dividends", "Dividends"),
        ["ifrs-full:DisclosureOfIncomeTaxExplanatory"] = new("income-tax", "Income tax"),
        ["ifrs-full:DisclosureOfAccountingJudgementsAndEstimatesExplanatory"] = new("accounting-judgements", "Accounting judgements and estimates"),
        ["ifrs-full:DisclosureOfObjectivesPoliciesAndProcessesForManagingCapitalExplanatory"] = new("capital-management", "Capital management"),
    };

    public static IReadOnlyDictionary<string, string> LabelByKey { get; } = ByConcept.Values.ToDictionary(n => n.Key, n => n.Label, StringComparer.Ordinal);
}
