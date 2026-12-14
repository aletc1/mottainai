using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class GetInstrumentHandler(IAppDbContext db, IInstrumentDataLoader loader, ExchangeCalendar calendar, TimeProvider clock)
    : IRequestHandler<GetInstrument, ValueTask<Result<InstrumentDetailDto>>>
{
    /// <summary>How long the page waits for a source before it shows what is stored. The fetch itself carries on and is stored for the next visit.</summary>
    public static readonly TimeSpan LoadBudget = TimeSpan.FromSeconds(15);

    private const int RecentDividends = 12;

    public async ValueTask<Result<InstrumentDetailDto>> Handle(GetInstrument request, CancellationToken cancellationToken)
    {
        if (!DisplayCurrencies.TryParse(request.Currency, out var display))
        {
            return Result.Fail<InstrumentDetailDto>(ErrorKind.Invalid, "invalid-currency");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail<InstrumentDetailDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        var id = instrument.Id;
        var blocks = AssetPageBlocks.For(instrument.AssetClass);
        var notices = await LoadAsync(instrument, blocks, cancellationToken);

        var quote = blocks.Contains(PageBlock.Quote) ? await db.MarketQuotes.AsNoTracking().FirstOrDefaultAsync(q => q.InstrumentId == id, cancellationToken) : null;
        var (shown, convert) = await ConversionAsync(quote, display, cancellationToken);

        var stored = await db.InstrumentRiskMetrics.AsNoTracking().Where(r => r.InstrumentId == id).ToListAsync(cancellationToken);
        var risk = new Dictionary<string, RiskMetricsDto>(StringComparer.Ordinal);
        // The figures come from the stored daily bars, so the sources of those bars are the figures' sources (more than one when the history was filled from several).
        var barSource = stored.Count > 0 ? string.Join(", ", (await db.MarketDailyBars.AsNoTracking().Where(b => b.InstrumentId == id).Select(b => b.Source).Distinct().ToListAsync(cancellationToken)).Order(StringComparer.Ordinal)) : null;
        foreach (var metrics in stored)
        {
            risk[metrics.Basis.ToString()] = (await RiskAsync(id, metrics, display, cancellationToken)) with { Source = barSource };
        }
        var catalogue = await db.BrokerCatalog.AsNoTracking().Where(c => c.InstrumentId == id).OrderBy(c => c.Source).FirstOrDefaultAsync(cancellationToken);
        var profile = await db.CompanyProfiles.AsNoTracking().Where(p => p.InstrumentId == id).OrderBy(p => p.Source).FirstOrDefaultAsync(cancellationToken);
        var about = await db.AssetDescriptions.AsNoTracking().Where(d => d.InstrumentId == id).OrderByDescending(d => d.Language == "es").FirstOrDefaultAsync(cancellationToken);

        DividendsDto? dividends = null;
        if (blocks.Contains(PageBlock.Dividends))
        {
            dividends = await DividendsAsync(id, quote, cancellationToken);
        }

        var currency = shown ?? quote?.Currency ?? instrument.Currency;
        var classification = await db.InstrumentClassifications.AsNoTracking().FirstOrDefaultAsync(c => c.InstrumentId == id, cancellationToken);
        var summary = InstrumentMapper.Summary(instrument, instrument.LogoUrl ?? profile?.LogoUrl) with { SectorKey = classification?.SectorKey, IndustryKey = classification?.IndustryKey };

        return Result.Ok(new InstrumentDetailDto(
            summary,
            instrument.IsActive,
            currency,
            MarketLinks.BrokerUrl(instrument.Isin),
            AssetPageBlocks.CannotBeBought(instrument.AssetClass),
            blocks.Select(BlockName).ToList(),
            quote is null ? null : ToQuote(quote, convert, shown, ExchangeOpen(instrument)),
            risk,
            blocks.Contains(PageBlock.KeyData) ? ToKeyData(instrument, quote, catalogue, profile, classification) : null,
            blocks.Contains(PageBlock.AnnualAccounts) ? await AnnualAccountsView.LoadAsync(db, id, display, cancellationToken) : null,
            dividends,
            about is null ? null : new AboutDto(about.Title, about.Text, about.Language, about.SourceUrl, about.Licence, about.FetchedAt),
            catalogue is null ? null : new CatalogueDto(catalogue.Source, catalogue.RawType, catalogue.SectorText, catalogue.Country ?? CountryNames.FromIsin(instrument.Isin), catalogue.Issuer, catalogue.Indices, catalogue.Derivatives, catalogue.FetchedAt),
            notices));
    }

    private bool ExchangeOpen(MarketInstrument instrument) => instrument.Venue is { } venue && calendar.Venues.Contains(venue) && calendar.IsOpen(venue, clock.GetUtcNow());

    private async Task<IReadOnlyList<string>> LoadAsync(MarketInstrument instrument, IReadOnlyList<PageBlock> blocks, CancellationToken cancellationToken)
    {
        if (!instrument.IsActive)
        {
            return ["instrument:inactive"];
        }

        var id = instrument.Id;
        var loads = new List<(string Name, Task<string?> Task)>();
        Task<string?>? history = null;
        if (blocks.Contains(PageBlock.Chart))
        {
            history = loader.EnsureHistoryAsync(id, cancellationToken);
            loads.Add(("quote", loader.EnsureQuoteAsync(id, cancellationToken)));
            loads.Add(("history", history));
        }

        if (blocks.Contains(PageBlock.Dividends))
        {
            // Whether a fund accumulates is told from its history (a long one with no dividend event), so the history goes first.
            loads.Add(("dividends", DividendsAfterAsync(id, history, cancellationToken)));
        }

        // Company profiles describe companies: an ETF or a commodity has none.
        if (instrument.AssetClass == AssetClass.Stock)
        {
            loads.Add(("profile", loader.EnsureProfileAsync(id, cancellationToken)));
        }

        // The annual accounts come after the history: it is what gives the stock its Yahoo symbol.
        if (blocks.Contains(PageBlock.AnnualAccounts))
        {
            loads.Add(("fundamentals", FundamentalsAfterAsync(id, history, cancellationToken)));
        }

        // The cash account's text is our own and is stored with the catalogue.
        if (blocks.Contains(PageBlock.About) && instrument.AssetClass is not (AssetClass.Cash or AssetClass.Other))
        {
            loads.Add(("description", loader.EnsureDescriptionAsync(id, cancellationToken)));
        }

        var notices = new List<string>();
        foreach (var (name, task) in loads)
        {
            string? code;
            try
            {
                code = await task.WaitAsync(LoadBudget, cancellationToken);
            }
            catch (TimeoutException)
            {
                code = "timeout";
            }

            if (code is not null)
            {
                notices.Add($"{name}:{code}");
            }
        }

        return notices;
    }

    private async Task<string?> FundamentalsAfterAsync(Guid id, Task<string?>? history, CancellationToken cancellationToken)
    {
        if (history is not null)
        {
            try
            {
                await history.WaitAsync(LoadBudget, cancellationToken);
            }
            catch (TimeoutException)
            {
                // Loaded with whatever symbol there is; without one there is nothing to ask.
            }
        }

        return await loader.EnsureFundamentalsAsync(id, cancellationToken);
    }

    private async Task<string?> DividendsAfterAsync(Guid id, Task<string?>? history, CancellationToken cancellationToken)
    {
        if (history is not null)
        {
            try
            {
                await history.WaitAsync(LoadBudget, cancellationToken);
            }
            catch (TimeoutException)
            {
                // The page stops waiting for the history on its own budget; the dividends are loaded with what there is.
            }
        }

        return await loader.EnsureDividendStatsAsync(id, cancellationToken);
    }

    private async Task<DividendsDto> DividendsAsync(Guid id, MarketQuote? quote, CancellationToken cancellationToken)
    {
        var stats = await db.MarketDividendStats.AsNoTracking().FirstOrDefaultAsync(s => s.InstrumentId == id, cancellationToken);
        var events = await db.MarketDividends.AsNoTracking().Where(d => d.InstrumentId == id).OrderByDescending(d => d.ExDate).Take(RecentDividends * 4).ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var year = events.Where(e => e.ExDate > today.AddYears(-1) && e.ExDate <= today).ToList();
        var eventCurrency = events.Select(e => e.Currency).FirstOrDefault(c => c is not null) ?? quote?.Currency;
        decimal? ttm = year.Count == 0 ? null : year.Sum(e => e.Amount);
        decimal? yield = stats?.AnnualRate is > 0 && quote is { Price: > 0 } ? Math.Round(stats.AnnualRate.Value / quote.Price, 6) : null;

        return new DividendsDto(
            (stats?.Distribution ?? DistributionKind.Unknown).ToString().ToLowerInvariant(),
            stats?.AnnualRate,
            yield,
            stats?.PayoutRatio,
            stats?.NextExDate,
            ttm,
            eventCurrency,
            events.Take(RecentDividends).Select(e => new DividendEventDto(e.ExDate, e.Amount, e.Currency)).ToList(),
            stats?.Source,
            stats?.FetchedAt);
    }

    /// <summary>The display currency and the conversion of a quote at the latest ECB rate; without a rate for either currency the quote stays in its own currency.</summary>
    private async Task<(string? Currency, Func<decimal, decimal> Convert)> ConversionAsync(MarketQuote? quote, string? display, CancellationToken cancellationToken)
    {
        if (quote is null || display is null || string.Equals(quote.Currency, display, StringComparison.OrdinalIgnoreCase))
        {
            return (null, value => value);
        }

        var fx = new FxTable(await db.FxRates.AsNoTracking().Where(r => r.Currency == display || r.Currency == quote.Currency).ToListAsync(cancellationToken));
        if (fx.Convert(1m, quote.Currency, display, DateOnly.MaxValue) is null)
        {
            return (null, value => value);
        }

        return (display, value => fx.Convert(value, quote.Currency, display, DateOnly.MaxValue)!.Value);
    }

    private static QuoteDto ToQuote(MarketQuote q, Func<decimal, decimal> convert, string? shown, bool open)
    {
        decimal? C(decimal? v) => v is null ? null : Math.Round(convert(v.Value), 8);

        return new QuoteDto(
            Math.Round(convert(q.Price), 8), C(q.Change), q.ChangePercent, C(q.DayLow), C(q.DayHigh), C(q.Low52Week), C(q.High52Week), C(q.PreviousClose),
            q.Volume, q.Exchange, shown ?? q.Currency, q.Currency, q.MarketTime, q.Source, q.FetchedAt, open);
    }

    /// <summary>
    /// The risk figures in the currency the page shows. A return in euros is not the return in dollars, so with a display currency other than the quoted one the figures are computed again
    /// from the series converted day by day; without rates they stay in the quoted currency (and say so through <c>Currency</c>).
    /// </summary>
    private async Task<RiskMetricsDto> RiskAsync(Guid id, InstrumentRiskMetrics stored, string? display, CancellationToken cancellationToken)
    {
        if (display is null || string.Equals(stored.Currency, display, StringComparison.OrdinalIgnoreCase))
        {
            return ToRisk(stored);
        }

        var series = await MarketSeries.LoadAsync(db, id, stored.Basis, display, null, cancellationToken);
        if (series.Notice is not null || RiskMetricsCalculator.Calculate(series.Points) is not { } computed)
        {
            return ToRisk(stored);
        }

        return new RiskMetricsDto(
            computed.AsOfDate, computed.YearsOfHistory, computed.AnnualisedReturn, computed.AnnualisedReturn5Y, computed.Volatility, computed.MaxDrawdown, computed.BestYear, computed.BestYearReturn,
            computed.WorstYear, computed.WorstYearReturn, computed.TotalReturn, computed.Worst12Months, computed.ReturnRiskRatio, computed.PositiveMonthsPct, series.Currency, stored.ComputedAt);
    }

    private static RiskMetricsDto ToRisk(InstrumentRiskMetrics r) => new(
        r.AsOfDate, r.YearsOfHistory, r.AnnualisedReturn10Y, r.AnnualisedReturn5Y, r.Volatility, r.MaxDrawdown, r.BestYear, r.BestYearReturn, r.WorstYear, r.WorstYearReturn,
        r.TotalReturn, r.Worst12Months, r.ReturnRiskRatio, r.PositiveMonthsPct, r.Currency, r.ComputedAt);

    private static KeyDataDto ToKeyData(MarketInstrument i, MarketQuote? quote, BrokerCatalogEntry? catalogue, MarketCompanyProfile? profile, InstrumentClassification? classification)
    {
        var sources = new List<string>();
        if (catalogue is not null)
        {
            sources.Add(catalogue.Source);
        }

        if (profile is not null)
        {
            sources.Add(profile.Source);
        }

        return new KeyDataDto(
            catalogue?.SectorText ?? profile?.Sector,
            profile?.Industry,
            profile?.Country ?? catalogue?.Country ?? CountryNames.FromIsin(i.Isin),
            profile?.Website,
            quote?.Exchange,
            quote?.Currency ?? i.Currency,
            i.DisplayTicker,
            i.Isin,
            sources,
            profile?.FetchedAt ?? catalogue?.FetchedAt,
            classification?.SectorKey,
            classification?.IndustryKey,
            classification?.Origin.ToString());
    }

    private static string BlockName(PageBlock block) => char.ToLowerInvariant(block.ToString()[0]) + block.ToString()[1..];
}
