namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// The English text that goes with a check for a model (the MCP answer): the question it answers and two sentences of "why it matters" that name the technical term. The page has its own sentences in both languages in the SPA dictionaries; these are only for
/// <c>get_checks</c>. General information: no word of advice (a test checks this file and the dictionaries for it).
/// </summary>
public static class CheckTexts
{
    public static readonly IReadOnlyDictionary<CheckQuestion, string> Questions = new Dictionary<CheckQuestion, string>
    {
        [CheckQuestion.Expensive] = "Is it expensive?",
        [CheckQuestion.Business] = "Is it a good business?",
        [CheckQuestion.Growth] = "Is it growing?",
        [CheckQuestion.Debt] = "Can it handle its debt?",
        [CheckQuestion.Risk] = "Is it risky?",
        [CheckQuestion.Data] = "Is the data reliable?",
    };

    /// <summary>The names of the nine criteria of the initial screen, for a model (INV-7b). The thresholds are in each criterion's figures.</summary>
    public static readonly IReadOnlyDictionary<string, string> ScreenCriteria = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [ScreenKeys.MarketCap] = "Market capitalisation above a floor, in US dollars",
        [ScreenKeys.RevenueCagr] = "Revenue growth, compound yearly rate",
        [ScreenKeys.EpsCagr] = "Earnings per share growth, compound yearly rate",
        [ScreenKeys.Roic] = "Return on invested capital",
        [ScreenKeys.Roe] = "Return on equity",
        [ScreenKeys.NetMargin] = "Net margin",
        [ScreenKeys.NetDebtEbitda] = "Net debt over EBITDA below a ceiling (net cash passes)",
        [ScreenKeys.FcfPositive] = "Free cash flow positive in the latest year",
        [ScreenKeys.PeBand] = "Price-to-earnings within a band",
    };

    /// <summary>What the initial screen is and is not, said once with it.</summary>
    public const string ScreenNote = "The initial screen is a deliberately demanding filter to narrow down the companies worth studying; many good companies fail it. A criterion that is not met is a fact about the company, not an alert, and a criterion without data is never counted as met. It is general information computed with fixed rules, not advice.";

    public static readonly IReadOnlyDictionary<string, string> WhyItMatters = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [CheckKeys.PriceVsRange] = "The valuation range comes from fixed rules (earnings per share in five years times a price-to-earnings multiple, discounted at 9 % a year) and is not a forecast. A price above the base value means the market already pays more than the rules' central case.",
        [CheckKeys.ImpliedReturn] = "The implied return is the yearly rate that would take today's price to the base scenario's value in five years, plus the dividend yield. Comparing it with a risk-free reference, such as Treasury bills, shows what the extra risk of owning a stock has to be paid with.",
        [CheckKeys.PeVsHistory] = "The price-to-earnings ratio (P/E) is the price divided by the earnings per share of a year. A company often trades near its own historical average, so a P/E well above it means the price has run ahead of earnings.",
        [CheckKeys.FcfYears] = "Free cash flow is the cash left after running the business and investing in it. A company that generates it in most years can pay its debts and dividends without borrowing.",
        [CheckKeys.MarginTrend] = "The operating margin is operating income divided by revenue: how much of each euro sold is left after the costs of running the business. Several falls in a row can mean rising costs or weaker pricing power.",
        [CheckKeys.QualityVsSector] = "Profitability here is operating income over total assets, ranked as a percentile within the company's sector (100 is the best). It compares companies that face similar economics: a low percentile means peers earn more from the same assets.",
        [CheckKeys.NetDebtEbitda] = "Net debt over EBITDA is how many years of operating profit (before depreciation) it would take to repay the debt after using the cash. The higher it is, the less room the company has if profits fall or interest rates rise.",
        [CheckKeys.Dilution] = "Dilution is the yearly growth in the number of shares. When a company issues new shares, each existing share becomes a smaller slice of the company.",
        [CheckKeys.Payout] = "The payout ratio is the dividend paid divided by free cash flow. Above 100 % the company pays out more than it generates, which has to be financed with debt, cash reserves or lower investment.",
        [CheckKeys.MaxDrawdown] = "The maximum drawdown is the largest fall from a peak to a later low in up to ten years. It shows how bad the worst stretch was, and whether a similar one could be sat through.",
        [CheckKeys.Volatility] = "Volatility measures how widely the daily price moves up and down, expressed over a year. Compared with the median of its region it shows whether this stock swings more than a typical one.",
        [CheckKeys.Rise12M] = "A large rise in twelve months can mean the price has run ahead of the company's results, and choosing a stock only for its rise is a common mistake. It is a reminder to check why the stock is of interest, not a prediction.",
        [CheckKeys.Fall12M] = "A large fall in twelve months can reflect a real problem or an overreaction, and the price alone does not say which. It is a reminder to find out why it fell.",
        [CheckKeys.ReportAge] = "Accounts describe the past: the older the latest annual report, the more the company may have changed since. Official reports are dated by their filing day; Yahoo's are dated by the year-end, so the age is approximate.",
        [CheckKeys.PriceAge] = "A stale price means that the figures built on it (valuation, return, moves) describe a market that has since changed. A price from the latest session or the one before is current enough for this purpose.",
        [CheckKeys.PeBand] = "The price-to-earnings ratio (P/E) is the price divided by the earnings per share of a year. A very high P/E asks the buyer to pay for growth that has not happened yet, while a very low one often means the market expects earnings to fall.",
        [CheckKeys.Peg] = "The PEG relates the P/E to the yearly growth of earnings per share. Here the growth is the past one, not a forecast, so it is only a reference: a PEG near or below 1 is usually read as a price in line with the growth.",
        [CheckKeys.PFcf] = "Price over free cash flow shows how many euros are paid for each euro of cash the company generates in a year, and its inverse is the free cash flow yield. It is less affected by accounting choices than the P/E.",
        [CheckKeys.Roic] = "Return on invested capital (ROIC) is the operating profit after tax divided by the money invested in the business, which is equity plus net debt. A return well above the cost of that capital means each euro invested creates value, and it is what lets a company grow by reinvesting.",
        [CheckKeys.RoicYears] = "This line counts how many of the last years the return on invested capital was at least 12 %. A high return in one year can be luck, while a high return year after year points to a lasting advantage.",
        [CheckKeys.Roe] = "Return on equity (ROE) is net profit divided by the shareholders' equity. A very high figure can come from heavy debt rather than from a good business, so it is read together with the debt lines.",
        [CheckKeys.NetMargin] = "The net margin is net profit divided by revenue: how much of each euro sold is left for shareholders. It is compared with competitors in the same sector, because normal margins differ widely between a supermarket and a software company.",
        [CheckKeys.RevenueCagr] = "Revenue growth is the compound yearly rate (CAGR) at which sales grew over the last years. A business that sells more every year has room to earn more, while shrinking sales make growing profit harder.",
        [CheckKeys.EpsCagr] = "Earnings per share growth is the compound yearly rate at which the profit that belongs to each share has grown. It is the growth that reaches the shareholder, after the effect of new shares or share repurchases.",
        [CheckKeys.FcfPerShareCagr] = "Free cash flow per share is the cash left after investing in the business, divided by the number of shares. Its growth shows whether the cash the company generates grows faster than its share count.",
        [CheckKeys.SalesVsProfit] = "This line compares the growth of sales with the growth of net profit over the same years. A company that sells more each year while earning less deserves a closer look at its costs and prices.",
        [CheckKeys.InterestCoverage] = "Interest coverage is operating profit divided by the interest paid on debt. The lower it is, the less room there is to pay interest if profits fall.",
        [CheckKeys.Origin] = "Where a figure comes from and how it was built changes how far it can be trusted: a personal-use source is not an official filing, and derived or inferred figures are estimates made from others. A draft sector map may place a company among the wrong peers.",
    };
}
