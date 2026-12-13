namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>Everything the home page shows, in one answer. <paramref name="InProgress"/> says the period contains today; <paramref name="HistoryStart"/> is the first booked movement in scope; <paramref name="Coverage"/> says where each active account's history starts and ends.</summary>
public sealed record DashboardOverviewDto(DateOnly From, DateOnly To, bool InProgress, DateOnly? HistoryStart, IReadOnlyList<CurrencyOverviewDto> Currencies, IReadOnlyList<AccountCoverageDto> Coverage);
