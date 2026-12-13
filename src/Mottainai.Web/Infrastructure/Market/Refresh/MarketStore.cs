using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The writes every refresh path shares: a quote, a history with its dividends, the risk figures. Tracked EF only (no bulk update, no raw SQL: the ban of <c>TenantFilterBypassTests</c> holds for
/// these global tables too, ADR 0017); the caller saves. Every value keeps its source and the time it was fetched.
/// </summary>
public static class MarketStore
{
    public const string Yahoo = "Yahoo Finance";

    public static async Task UpsertQuotesAsync(MottainaiDbContext db, IReadOnlyDictionary<Guid, QuoteSnapshot> quotes, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ids = quotes.Keys.ToList();
        var existing = (await db.MarketQuotes.Where(q => ids.Contains(q.InstrumentId)).ToListAsync(cancellationToken)).ToDictionary(q => q.InstrumentId);
        foreach (var (id, snapshot) in quotes)
        {
            if (!existing.TryGetValue(id, out var row))
            {
                row = new MarketQuote { InstrumentId = id, Currency = "XXX", Source = Yahoo };
                db.MarketQuotes.Add(row);
            }

            row.Price = snapshot.Price;
            row.Change = snapshot.Change;
            row.ChangePercent = snapshot.ChangePercent;
            row.DayLow = snapshot.DayLow;
            row.DayHigh = snapshot.DayHigh;
            row.Low52Week = snapshot.Low52Week;
            row.High52Week = snapshot.High52Week;
            row.PreviousClose = snapshot.PreviousClose;
            row.Volume = snapshot.Volume;
            row.Exchange = snapshot.Exchange;
            row.Currency = snapshot.Currency ?? row.Currency;
            row.MarketTime = snapshot.MarketTime;
            row.Source = Yahoo;
            row.FetchedAt = now;
        }
    }

    /// <summary>Stores a full history: bars and dividends are added or updated by their date (a later fetch carries re-adjusted closes), never duplicated.</summary>
    public static async Task ApplyHistoryAsync(MottainaiDbContext db, Guid instrumentId, DailyHistory history, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var bars = await db.MarketDailyBars.Where(b => b.InstrumentId == instrumentId).ToDictionaryAsync(b => b.BarDate, cancellationToken);
        // A source can repeat a day (the live last row): the last one wins, and the key is never added twice.
        foreach (var bar in history.Bars.GroupBy(b => b.Date).Select(g => g.Last()))
        {
            if (!bars.TryGetValue(bar.Date, out var row))
            {
                row = new MarketDailyBar { InstrumentId = instrumentId, BarDate = bar.Date, Source = Yahoo };
                db.MarketDailyBars.Add(row);
            }

            row.Open = bar.Open;
            row.High = bar.High;
            row.Low = bar.Low;
            row.Close = bar.Close;
            row.AdjClose = bar.AdjClose;
            row.Volume = bar.Volume;
            row.Currency = history.Currency;
            row.FetchedAt = now;
        }

        var dividends = await db.MarketDividends.Where(d => d.InstrumentId == instrumentId).ToDictionaryAsync(d => d.ExDate, cancellationToken);
        foreach (var dividend in history.Dividends.GroupBy(d => d.ExDate).Select(g => g.Last()))
        {
            if (!dividends.TryGetValue(dividend.ExDate, out var row))
            {
                row = new MarketDividend { InstrumentId = instrumentId, ExDate = dividend.ExDate, Source = Yahoo };
                db.MarketDividends.Add(row);
            }

            row.Amount = dividend.Amount;
            row.Currency = history.Currency;
            row.FetchedAt = now;
        }
    }

    /// <summary>Recomputes the risk figures on both bases from the stored (or just fetched) bars.</summary>
    public static async Task RecomputeRiskAsync(MottainaiDbContext db, Guid instrumentId, IReadOnlyList<DailyBar> bars, string? currency, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await db.InstrumentRiskMetrics.Where(m => m.InstrumentId == instrumentId).ToDictionaryAsync(m => m.Basis, cancellationToken);
        foreach (var (basis, series) in new[]
        {
            (ReturnBasis.TotalReturn, bars.Select(b => new PricePoint(b.Date, b.AdjClose)).ToList()),
            (ReturnBasis.PriceOnly, bars.Select(b => new PricePoint(b.Date, b.Close)).ToList()),
        })
        {
            var metrics = RiskMetricsCalculator.Calculate(series);
            if (metrics is null)
            {
                continue;
            }

            if (!existing.TryGetValue(basis, out var row))
            {
                row = new InstrumentRiskMetrics { InstrumentId = instrumentId, Basis = basis };
                db.InstrumentRiskMetrics.Add(row);
            }

            row.AsOfDate = metrics.AsOfDate;
            row.Currency = currency;
            row.YearsOfHistory = metrics.YearsOfHistory;
            row.AnnualisedReturn10Y = metrics.AnnualisedReturn;
            row.AnnualisedReturn5Y = metrics.AnnualisedReturn5Y;
            row.Volatility = metrics.Volatility;
            row.MaxDrawdown = metrics.MaxDrawdown;
            row.BestYear = metrics.BestYear;
            row.BestYearReturn = metrics.BestYearReturn;
            row.WorstYear = metrics.WorstYear;
            row.WorstYearReturn = metrics.WorstYearReturn;
            row.TotalReturn = metrics.TotalReturn;
            row.Worst12Months = metrics.Worst12Months;
            row.ReturnRiskRatio = metrics.ReturnRiskRatio;
            row.PositiveMonthsPct = metrics.PositiveMonthsPct;
            row.ComputedAt = now;
        }
    }

    public static async Task<List<DailyBar>> LoadBarsAsync(MottainaiDbContext db, Guid instrumentId, CancellationToken cancellationToken) =>
        (await db.MarketDailyBars.Where(b => b.InstrumentId == instrumentId).OrderBy(b => b.BarDate)
            .Select(b => new { b.BarDate, b.Open, b.High, b.Low, b.Close, b.AdjClose, b.Volume }).ToListAsync(cancellationToken))
        .ConvertAll(b => new DailyBar(b.BarDate, b.Open, b.High, b.Low, b.Close, b.AdjClose, b.Volume));
}
