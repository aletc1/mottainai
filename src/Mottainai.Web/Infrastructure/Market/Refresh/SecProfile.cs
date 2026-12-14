using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>What a company's own SEC record tells us (INV-5): its industry code, its newest annual report, and whether it belongs to the universe the facts are read for.</summary>
public static class SecProfile
{
    private static readonly string[] AnnualForms = ["10-K", "10-K405", "10-KT", "20-F", "40-F"];

    public static bool IsAnnualReport(string form) => AnnualForms.Contains(form, StringComparer.OrdinalIgnoreCase);

    /// <summary>Applies a submissions record (null: the SEC has none) to a company. The tickers come from the tickers file and are not touched here.</summary>
    public static void Apply(OfficialCompany company, SecSubmission? submission, DateOnly today, DateTimeOffset now)
    {
        company.ProfileAt = now;
        company.UpdatedAt = now;
        if (submission is null)
        {
            company.InUniverse = false;
            company.LastErrorCode = "no-record";

            return;
        }

        company.LastErrorCode = null;
        company.Name = submission.Name is { Length: > 0 } name ? Cut(name, 200) : company.Name;
        company.Sic = submission.Sic is { Length: 4 } sic && sic.All(char.IsAsciiDigit) ? sic : null;
        company.EntityType = submission.EntityType is { } type ? Cut(type, 20) : null;
        var annual = submission.Filings.Where(f => IsAnnualReport(f.Form)).OrderByDescending(f => f.FiledOn).FirstOrDefault();
        company.LastAnnualForm = annual?.Form;
        company.LastAnnualFiledOn = annual?.FiledOn;
        var fundForms = submission.Filings.Any(f => SecUniverseRules.IsFundForm(f.Form));
        var hasRecent = SecUniverseRules.HasRecentAnnualReport(company.LastAnnualFiledOn, today);
        company.InUniverse = SecUniverseRules.IsUsExchange(company.Exchange)
            && company.Tickers.Any(t => SecUniverseRules.KindOf(t, company.Sic, company.EntityType, fundForms, hasRecent) == SecFilerKind.OperatingCompany);
    }

    private static string Cut(string text, int length) => text.Length > length ? text[..length] : text;
}
