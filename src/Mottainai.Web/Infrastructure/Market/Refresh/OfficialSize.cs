using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

public static class OfficialSize
{
    /// <summary>The size of a company nothing prices: its public float, else its latest revenue, in euros at the rate of that date; unknown when the currency has no rate. Never called a market cap.</summary>
    public static void Set(OfficialCompany company, OfficialAccounts accounts, FxTable fx)
    {
        (decimal Value, string Currency, DateOnly Date, string Basis)? size = accounts.PublicFloat is { } pf
            ? (pf.Value, pf.Currency, pf.AsOf, "public-float")
            : accounts.Current.LastOrDefault(v => v.Figures.ContainsKey(FundamentalFigures.Revenue)) is { } year ? (year.Figures[FundamentalFigures.Revenue], year.Currency, year.PeriodEnd, "revenue") : null;
        if (size is not { } s)
        {
            return;
        }

        (company.SizeValue, company.SizeBasis, company.SizeCurrency) = (s.Value, s.Basis, s.Currency);
        company.SizeEur = fx.Convert(s.Value, s.Currency, "EUR", s.Date);
    }
}
