namespace Mottainai.Web.Application.Market.Official;

/// <summary>What a listed ticker of the SEC's list is (INV-3 section 5): only an operating company with a recent annual report and a common listing has accounts to read.</summary>
public enum SecFilerKind
{
    OperatingCompany,
    BlankCheck,
    FundOrTrust,
    NonCommonListing,
    NoRecentAnnualReport,
}
