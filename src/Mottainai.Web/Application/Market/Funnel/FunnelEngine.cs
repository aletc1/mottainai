using System.Globalization;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The weekly screen as a pure function of stored data: the same companies, parameters, rates and as-of instant always give the same ranks. It reads no clock, no random number and no unordered
/// collection (everything is sorted by the instrument key first), and no price history takes part in a rule (past performance never scores): history is read only by the valuation range.
/// <see cref="Screen"/> is stages 0 to 2 (universe, exclusions, eliminatory filters); <see cref="Complete"/> is stages 3 to 5 (quality, price, score) and the valuation range.
/// </summary>
public static class FunnelEngine
{
    public static FunnelScreen Screen(IReadOnlyList<FunnelCompany> companies, FunnelParameters p, DateTimeOffset asOf)
    {
        var ordered = companies.OrderBy(c => c.Key, StringComparer.Ordinal).ToList();
        var normalised = ordered.ToDictionary(c => c.InstrumentId, c => NormaliseYears(c.Years));
        var classRule = ordered.ToDictionary(c => c.InstrumentId, c => ClassRule(c, p));
        var notRepresentative = ShareClasses(ordered, classRule, normalised, p, asOf);

        var stopped = new List<FunnelEvaluation>();
        var works = new List<CompanyWork>();
        foreach (var company in ordered)
        {
            var years = normalised[company.InstrumentId];
            var failure = classRule[company.InstrumentId];
            if (failure is null && notRepresentative.TryGetValue(company.InstrumentId, out var representative))
            {
                failure = new Failure(FunnelReason.Filter, "share-class", representative);
            }

            failure ??= UniverseRule(company, years, p, asOf);
            if (failure is not null)
            {
                stopped.Add(Stop(company, 0, failure));
                continue;
            }

            var work = new CompanyWork(company, years);
            if (ExclusionRule(work, p, asOf) is { } exclusion)
            {
                stopped.Add(Stop(company, 1, exclusion));
                continue;
            }

            // From here on the company has a valuation range to compute, whether or not it passes the filters, so it stays in the list of works.
            work.Evaluation = FilterRule(work, p) is { } filter ? Stop(company, 2, filter) : Base(company, 2);
            work.Evaluation = work.Evaluation with { Metrics = MetricsOf(work, p) };
            works.Add(work);
        }

        return new FunnelScreen(works, stopped, asOf);
    }

    public static IReadOnlyList<FunnelEvaluation> Complete(FunnelScreen screen, IReadOnlyDictionary<Guid, IReadOnlyList<FunnelYearEndClose>> closes, FunnelParameters p, FxTable fx)
    {
        // Stages 3 to 5 only concern the companies that passed the filters; the others (stopped at stage 2) are in the list for their valuation range.
        var survivors = screen.Works.Where(w => w.Evaluation.Stage == 2 && w.Evaluation.Reason is null).ToList();
        var peerLevel = new Dictionary<Guid, bool>();

        var quality = RankQuality(survivors, p, peerLevel);
        var priced = Price(survivors, p, fx, screen.AsOf, peerLevel);

        var scored = new List<(CompanyWork Work, decimal Score)>();
        foreach (var work in survivors)
        {
            if (quality.Stopped.TryGetValue(work.Company.InstrumentId, out var q))
            {
                work.Evaluation = work.Evaluation with { Stage = 3, Reason = q.Reason, FailedRule = q.Rule, FailedValue = q.Value };
                continue;
            }

            if (priced.Stopped.TryGetValue(work.Company.InstrumentId, out var s))
            {
                work.Evaluation = work.Evaluation with { Stage = 4, Reason = s.Reason, FailedRule = s.Rule, FailedValue = s.Value, Quality = work.Quality, QualityPct = quality.Percentiles[work.Company.InstrumentId] };
                continue;
            }

            var qp = quality.Percentiles[work.Company.InstrumentId];
            var (fp, ep) = priced.Percentiles[work.Company.InstrumentId];
            var pricePct = (fp + ep) / 2m;
            var weights = p.QualityWeight + p.PriceWeight;
            var score = weights > 0 ? Math.Round((p.QualityWeight * qp + p.PriceWeight * pricePct) / weights, 6, MidpointRounding.AwayFromZero) : 0m;
            work.Evaluation = work.Evaluation with
            {
                Stage = 5,
                Quality = work.Quality,
                FcfYield = work.FcfYield,
                EvEbitda = work.EvEbitda,
                QualityPct = qp,
                FcfYieldPct = fp,
                EvEbitdaPct = ep,
                PricePct = Math.Round(pricePct, 6, MidpointRounding.AwayFromZero),
                Score = score,
                PeerLevel = peerLevel.GetValueOrDefault(work.Company.InstrumentId) ? "all" : "sector",
            };
            scored.Add((work, score));
        }

        // Score first, then the steadier free cash flow (lower coefficient of variation, a missing one last), then the key: no two companies ever tie.
        var ranked = scored
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Work.FcfCv is null ? 1 : 0)
            .ThenBy(x => x.Work.FcfCv ?? 0m)
            .ThenBy(x => x.Work.Company.Key, StringComparer.Ordinal)
            .ToList();
        for (var i = 0; i < ranked.Count; i++)
        {
            ranked[i].Work.Evaluation = ranked[i].Work.Evaluation with { GlobalRank = i + 1 };
        }

        foreach (var w in screen.Works)
        {
            w.Evaluation = w.Evaluation with { NetDebtEbitda = w.NetDebtEbitda, ShareGrowth = w.ShareGrowth, FcfCv = w.FcfCv };
        }

        ApplyValuations(screen.Works, closes, p, fx);

        return [.. screen.Stopped.Concat(screen.Works.Select(w => w.Evaluation)).OrderBy(e => e.Key, StringComparer.Ordinal)];
    }

    // ---------------------------------------------------------------- stage 0

    private static Failure? ClassRule(FunnelCompany c, FunnelParameters p)
    {
        if (!c.IsActive)
        {
            return new Failure(FunnelReason.Filter, "inactive", null);
        }

        if (!SecurityKinds.IsOrdinaryShare(c.SecurityType))
        {
            return new Failure(FunnelReason.Filter, "security-type", c.SecurityType);
        }

        if (string.Equals(c.SourceIndustry, FundamentalsUniverse.ShellIndustry, StringComparison.OrdinalIgnoreCase))
        {
            return new Failure(FunnelReason.Filter, "shell-company", null);
        }

        return c.Region is { } region && p.RankedRegions.Contains(region) ? null : new Failure(FunnelReason.Filter, "region", c.Region?.ToString());
    }

    /// <summary>For every company that shares an issuer with another, the key of the one that represents it (the others are not ranked): the one that passes the universe rules (a stale price on one line must not remove the company), then the one with accounts, then the biggest, then the first by key.</summary>
    private static Dictionary<Guid, string> ShareClasses(
        List<FunnelCompany> ordered,
        Dictionary<Guid, Failure?> classRule,
        Dictionary<Guid, List<MarketFundamentalYear>> years,
        FunnelParameters p,
        DateTimeOffset asOf)
    {
        var result = new Dictionary<Guid, string>();
        foreach (var group in ordered.Where(c => classRule[c.InstrumentId] is null && CompanyKey(c) is not null).GroupBy(c => CompanyKey(c)!, StringComparer.Ordinal))
        {
            var members = group.ToList();
            if (members.Count < 2)
            {
                continue;
            }

            var representative = members
                .OrderByDescending(c => UniverseRule(c, years[c.InstrumentId], p, asOf) is null)
                .ThenByDescending(c => years[c.InstrumentId].Count >= p.MinYears)
                .ThenByDescending(c => c.MarketCapEur ?? -1m)
                .ThenBy(c => c.Key, StringComparer.Ordinal)
                .First();
            foreach (var other in members.Where(m => m.InstrumentId != representative.InstrumentId))
            {
                result[other.InstrumentId] = representative.Key;
            }
        }

        return result;
    }

    /// <summary>What makes two stocks one company: the issuer's LEI, else (INV-5) the official company both read the accounts of. A stock with neither is its own company.</summary>
    private static string? CompanyKey(FunnelCompany c) =>
        !string.IsNullOrWhiteSpace(c.IssuerLei) ? c.IssuerLei.Trim().ToUpperInvariant() : c.OfficialCompanyId is { } company ? $"company:{company:N}" : null;

    private static Failure? UniverseRule(FunnelCompany c, List<MarketFundamentalYear> years, FunnelParameters p, DateTimeOffset asOf)
    {
        if (!c.HasSymbol)
        {
            return new Failure(FunnelReason.Data, "no-symbol", null);
        }

        if (c.MarketCapEur is not { } cap)
        {
            return new Failure(FunnelReason.Data, "no-market-cap", null);
        }

        if (cap < p.MinMarketCapEur)
        {
            return new Failure(FunnelReason.Filter, "min-market-cap", Num(cap));
        }

        if (c.Price is not > 0)
        {
            return new Failure(FunnelReason.Data, "no-price", null);
        }

        if (c.PriceAt is not { } at || asOf - at > TimeSpan.FromDays(p.MaxPriceAgeDays))
        {
            return new Failure(FunnelReason.Data, "stale-price", c.PriceAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (years.Count < p.MinYears)
        {
            return new Failure(FunnelReason.Data, "few-years", years.Count.ToString(CultureInfo.InvariantCulture));
        }

        return string.IsNullOrWhiteSpace(c.SectorKey) ? new Failure(FunnelReason.Data, "no-sector", null) : null;
    }

    /// <summary>One row per fiscal year (the first, as the caller gives them in order of preference), oldest first, and only the years in the currency of the latest one: a company that changed its reporting currency is compared in the new one.</summary>
    private static List<MarketFundamentalYear> NormaliseYears(IReadOnlyList<MarketFundamentalYear> years)
    {
        var perYear = years.Where(y => y.SupersededAt is null).GroupBy(y => y.FiscalYear).Select(g => g.First()).OrderBy(y => y.FiscalYear).ToList();
        if (perYear.Count == 0)
        {
            return perYear;
        }

        var currency = perYear[^1].Currency;

        return perYear.Where(y => string.Equals(y.Currency, currency, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    // ---------------------------------------------------------------- stage 1

    private static Failure? ExclusionRule(CompanyWork w, FunnelParameters p, DateTimeOffset asOf)
    {
        var taxonomy = Taxonomy.Current;
        if (taxonomy.IsExcludedFromFunnel(w.Company.SectorKey, w.Company.IndustryKey))
        {
            var group = w.Company.IndustryKey is not null ? taxonomy.Industry(w.Company.IndustryKey)?.Funnel : null;

            return new Failure(FunnelReason.Filter, group is null or "included" ? "excluded-financial" : group, null);
        }

        var oldest = DateOnly.FromDateTime(asOf.UtcDateTime).AddMonths(-p.MaxAccountsAgeMonths);

        return w.Latest.PeriodEnd < oldest ? new Failure(FunnelReason.Filter, "stale-accounts", w.Latest.PeriodEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) : null;
    }

    // ---------------------------------------------------------------- stage 2

    private static Failure? FilterRule(CompanyWork w, FunnelParameters p)
    {
        // Free cash flow positive in most years of the window. With fewer years than the window the requirement shrinks by the years that do not exist (4 of 5 becomes 3 of 4).
        var window = w.Years.TakeLast(p.FcfWindow).ToList();
        var required = Math.Max(1, p.FcfPositiveYears - (p.FcfWindow - window.Count));
        w.FcfRule = $"{required}/{window.Count}";
        var fcf = window.Select(FunnelAccounts.Fcf).ToList();
        var known = fcf.Count(v => v is not null);
        if (known < required)
        {
            return new Failure(FunnelReason.Data, "free-cash-flow", $"{known} of {window.Count} years");
        }

        w.FcfCv = CoefficientOfVariation(fcf.Where(v => v is not null).Select(v => v!.Value).ToList());
        var positives = fcf.Count(v => v > 0);
        if (positives < required)
        {
            return new Failure(FunnelReason.Filter, "fcf-positive", $"{positives} of {window.Count} (needs {required})");
        }

        // Net debt over EBITDA below the limit; net cash passes whatever the EBITDA is.
        (w.NetDebt, w.NetDebtBasis) = FunnelAccounts.NetDebt(w.Latest);
        (w.Ebitda, w.EbitdaBasis) = FunnelAccounts.Ebitda(w.Latest);
        if (w.NetDebt is not { } netDebt)
        {
            return new Failure(FunnelReason.Data, "net-debt", null);
        }

        if (w.Ebitda is > 0 and var ebitda)
        {
            w.NetDebtEbitda = Math.Round(netDebt / ebitda, 6, MidpointRounding.AwayFromZero);
        }

        if (netDebt > 0)
        {
            if (w.Ebitda is not { } e)
            {
                return new Failure(FunnelReason.Data, "ebitda", null);
            }

            if (e <= 0)
            {
                return new Failure(FunnelReason.Filter, "net-debt-ebitda", "EBITDA not positive");
            }

            if (w.NetDebtEbitda >= p.MaxNetDebtToEbitda)
            {
                return new Failure(FunnelReason.Filter, "net-debt-ebitda", Num(w.NetDebtEbitda!.Value));
            }
        }

        // The share count must not grow faster than the limit a year over the window.
        var earlier = w.Years.FirstOrDefault(y => y.FiscalYear == w.Latest.FiscalYear - p.ShareGrowthYears);
        if (earlier is null || FunnelAccounts.SharePair(w.Latest, earlier) is not { } shares)
        {
            return new Failure(FunnelReason.Data, "shares", null);
        }

        w.SharesBasis = shares.Basis;
        var growth = DecimalMath.Root(shares.Latest / shares.Earlier, p.ShareGrowthYears) - 1m;
        if (growth is not { } g)
        {
            return new Failure(FunnelReason.Data, "shares", null);
        }

        w.ShareGrowth = Math.Round(g, 6, MidpointRounding.AwayFromZero);

        return w.ShareGrowth > p.MaxShareGrowth ? new Failure(FunnelReason.Filter, "dilution", Num(w.ShareGrowth.Value)) : null;
    }

    /// <summary>The standard deviation over the mean's size: how steady a series is. Scaled by the mean first, so a very large figure cannot overflow when squared. Null for a series of one or a mean of zero.</summary>
    private static decimal? CoefficientOfVariation(List<decimal> values)
    {
        if (values.Count < 2)
        {
            return null;
        }

        var mean = values.Sum() / values.Count;
        if (mean == 0)
        {
            return null;
        }

        var scaled = values.Select(v => v / Math.Abs(mean)).ToList();
        var centre = scaled.Sum() / scaled.Count;
        var variance = scaled.Sum(v => (v - centre) * (v - centre)) / (scaled.Count - 1);

        return DecimalMath.Sqrt(variance) is { } sd ? Math.Round(sd, 6, MidpointRounding.AwayFromZero) : null;
    }

    // ---------------------------------------------------------------- stage 3

    private sealed record QualityRanks(Dictionary<Guid, decimal> Percentiles, Dictionary<Guid, Failure> Stopped);

    private static QualityRanks RankQuality(List<CompanyWork> survivors, FunnelParameters p, Dictionary<Guid, bool> peerLevel)
    {
        var stopped = new Dictionary<Guid, Failure>();
        var values = new List<(string Sector, decimal Value, Guid Id)>();
        foreach (var w in survivors)
        {
            if (w.Latest.OperatingIncome is not { } income)
            {
                stopped[w.Company.InstrumentId] = new Failure(FunnelReason.Data, "operating-income", null);
            }
            else if (w.Latest.TotalAssets is not { } assets || assets <= 0)
            {
                stopped[w.Company.InstrumentId] = new Failure(FunnelReason.Data, "total-assets", null);
            }
            else
            {
                w.Quality = Math.Round(income / assets, 8, MidpointRounding.AwayFromZero);
                values.Add((w.SectorKey, w.Quality.Value, w.Company.InstrumentId));
            }
        }

        var peers = new SectorPeers([.. values.Select(v => (v.Sector, v.Value))], higherIsBetter: true, p.MinPeers);
        var percentiles = new Dictionary<Guid, decimal>();
        foreach (var (sector, value, id) in values)
        {
            var (pct, level) = peers.Rank(sector, value);
            percentiles[id] = pct;
            peerLevel[id] = level == "all";
        }

        // A company stopped here has its own evaluation written by the caller; give it the figures it has.
        foreach (var w in survivors.Where(w => stopped.ContainsKey(w.Company.InstrumentId)))
        {
            w.Evaluation = w.Evaluation with { Quality = w.Quality };
        }

        return new QualityRanks(percentiles, stopped);
    }

    // ---------------------------------------------------------------- stage 4

    private sealed record PriceRanks(Dictionary<Guid, (decimal FcfYield, decimal EvEbitda)> Percentiles, Dictionary<Guid, Failure> Stopped);

    private static PriceRanks Price(List<CompanyWork> survivors, FunnelParameters p, FxTable fx, DateTimeOffset asOf, Dictionary<Guid, bool> peerLevel)
    {
        var stopped = new Dictionary<Guid, Failure>();
        var fcfValues = new List<(string Sector, decimal Value, Guid Id)>();
        var evValues = new List<(string Sector, decimal Value, Guid Id)>();
        foreach (var w in survivors.Where(w => w.Quality is not null))
        {
            var id = w.Company.InstrumentId;
            (w.CapAccounts, w.PriceAccounts) = InAccountsCurrency(w, fx);
            if (w.CapAccounts is not > 0)
            {
                stopped[id] = new Failure(FunnelReason.Data, "fx", w.Company.MarketCapCurrency);
                continue;
            }

            if (FunnelAccounts.Fcf(w.Latest) is not { } fcf)
            {
                stopped[id] = new Failure(FunnelReason.Data, "free-cash-flow", null);
                continue;
            }

            if (w.Ebitda is not { } ebitda)
            {
                stopped[id] = new Failure(FunnelReason.Data, "ebitda", null);
                continue;
            }

            w.FcfYield = Math.Round(fcf / w.CapAccounts.Value, 8, MidpointRounding.AwayFromZero);
            w.EvEbitda = ebitda > 0 ? Math.Round((w.CapAccounts.Value + w.NetDebt!.Value) / ebitda, 6, MidpointRounding.AwayFromZero) : null;
            fcfValues.Add((w.SectorKey, w.FcfYield.Value, id));
            // A company whose EBITDA is not positive (only possible with net cash) is ranked last on this metric.
            evValues.Add((w.SectorKey, w.EvEbitda ?? decimal.MaxValue, id));
        }

        var fcfPeers = new SectorPeers([.. fcfValues.Select(v => (v.Sector, v.Value))], higherIsBetter: true, p.MinPeers);
        var evPeers = new SectorPeers([.. evValues.Select(v => (v.Sector, v.Value))], higherIsBetter: false, p.MinPeers);
        var percentiles = new Dictionary<Guid, (decimal, decimal)>();
        var evById = evValues.ToDictionary(v => v.Id, v => v.Value);
        foreach (var (sector, value, id) in fcfValues)
        {
            var (fp, fl) = fcfPeers.Rank(sector, value);
            var (ep, el) = evPeers.Rank(sector, evById[id]);
            percentiles[id] = (fp, ep);
            peerLevel[id] = peerLevel.GetValueOrDefault(id) || fl == "all" || el == "all";
        }

        return new PriceRanks(percentiles, stopped);
    }

    /// <summary>The market cap and the price in the currency of the accounts, at the ECB rate of the price's date; null when either currency has no rate.</summary>
    private static (decimal? Cap, decimal? Price) InAccountsCurrency(CompanyWork w, FxTable fx)
    {
        var c = w.Company;
        var date = DateOnly.FromDateTime((c.PriceAt ?? c.MarketCapAt ?? DateTimeOffset.MinValue).UtcDateTime);
        var quote = c.MarketCapCurrency;
        decimal? cap = c.MarketCap is { } mc && quote is not null ? fx.Convert(mc, quote, w.Currency, date) : c.MarketCapEur is { } eur ? fx.Convert(eur, "EUR", w.Currency, date) : null;
        decimal? price = c.Price is { } pr && quote is not null ? fx.Convert(pr, quote, w.Currency, date) : null;

        return (cap, price);
    }

    // ---------------------------------------------------------------- valuation and metrics

    private static void ApplyValuations(IReadOnlyList<CompanyWork> works, IReadOnlyDictionary<Guid, IReadOnlyList<FunnelYearEndClose>> closes, FunnelParameters p, FxTable fx)
    {
        var inputs = works.Select(w =>
        {
            var (cap, price) = w.CapAccounts is not null ? (w.CapAccounts, w.PriceAccounts) : InAccountsCurrency(w, fx);

            return new ValuationInput(w.Company.InstrumentId, w.SectorKey, w.Currency, w.Years, cap, price, closes.GetValueOrDefault(w.Company.InstrumentId) ?? []);
        }).ToList();
        var ranges = ValuationCalculator.Compute(inputs, p, fx);
        foreach (var w in works)
        {
            var (range, pe) = ranges[w.Company.InstrumentId];
            w.Evaluation = w.Evaluation with { Valuation = range, Pe = pe };
        }
    }

    private static FunnelMetrics MetricsOf(CompanyWork w, FunnelParameters p)
    {
        var latest = w.Latest;
        MetricFigure Figure(decimal? value, string? basis, MarketFundamentalYear y) => new(value, y.FiscalYear, y.Currency, y.Source, y.FetchedAt, basis);
        var figures = new SortedDictionary<string, MetricFigure>(StringComparer.Ordinal)
        {
            ["operatingIncome"] = Figure(latest.OperatingIncome, FunnelAccounts.Reported, latest),
            ["totalAssets"] = Figure(latest.TotalAssets, FunnelAccounts.Reported, latest),
            ["freeCashFlow"] = Figure(FunnelAccounts.Fcf(latest), latest.FreeCashFlow is null ? "operating-cash-flow-minus-capex" : FunnelAccounts.Reported, latest),
            ["ebitda"] = Figure(FunnelAccounts.Ebitda(latest).Value, FunnelAccounts.Ebitda(latest).Basis, latest),
            ["netDebt"] = Figure(FunnelAccounts.NetDebt(latest).Value, FunnelAccounts.NetDebt(latest).Basis, latest),
            ["eps"] = Figure(FunnelAccounts.Eps(latest).Value, FunnelAccounts.Eps(latest).Basis, latest),
            ["dividendsPaid"] = Figure(latest.DividendsPaid, FunnelAccounts.Reported, latest),
        };
        if (w.Years.FirstOrDefault(y => y.FiscalYear == latest.FiscalYear - p.ShareGrowthYears) is { } earlier && FunnelAccounts.SharePair(latest, earlier) is { } pair)
        {
            figures["sharesLatest"] = Figure(pair.Latest, pair.Basis, latest);
            figures["sharesEarlier"] = Figure(pair.Earlier, pair.Basis, earlier);
        }

        var c = w.Company;

        return new FunnelMetrics(
            figures,
            [.. w.Years.TakeLast(p.FcfWindow).Select(y => new MetricYear(y.FiscalYear, FunnelAccounts.Fcf(y)))],
            w.FcfRule,
            c.MarketCap,
            c.MarketCapCurrency,
            c.MarketCapAt,
            c.Price,
            c.MarketCapCurrency,
            c.PriceAt,
            w.Currency);
    }

    // ---------------------------------------------------------------- helpers

    private static FunnelEvaluation Base(FunnelCompany c, int stage) =>
        new(c.InstrumentId, c.Key, c.Region, c.Country, c.SectorKey, c.IndustryKey, c.ClassificationOrigin, stage, null, null, null);

    private static FunnelEvaluation Stop(FunnelCompany c, int stage, Failure failure) =>
        new(c.InstrumentId, c.Key, c.Region, c.Country, c.SectorKey, c.IndustryKey, c.ClassificationOrigin, stage, failure.Reason, failure.Rule, failure.Value);

    private static string Num(decimal value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}
