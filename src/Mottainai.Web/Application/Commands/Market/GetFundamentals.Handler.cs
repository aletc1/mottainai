using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class GetFundamentalsHandler(IAppDbContext db, IInstrumentDataLoader loader) : IRequestHandler<GetFundamentals, ValueTask<Result<FundamentalsDetailDto>>>
{
    private const string Source = "yahoo-fundamentals";

    public async ValueTask<Result<FundamentalsDetailDto>> Handle(GetFundamentals request, CancellationToken cancellationToken)
    {
        if (!DisplayCurrencies.TryParse(request.Currency, out var display))
        {
            return Result.Fail<FundamentalsDetailDto>(ErrorKind.Invalid, "invalid-currency");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail<FundamentalsDetailDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        if (instrument.AssetClass != AssetClass.Stock)
        {
            return Result.Fail<FundamentalsDetailDto>(ErrorKind.Invalid, "not-a-company");
        }

        var id = instrument.Id;
        var notices = new List<string>();
        // The accounts need the stock's symbol, which the history load resolves; the same order as the asset page.
        var history = loader.EnsureHistoryAsync(id, cancellationToken);
        try
        {
            await history.WaitAsync(GetInstrumentHandler.LoadBudget, cancellationToken);
        }
        catch (TimeoutException)
        {
            notices.Add("history:timeout");
        }

        string? code;
        try
        {
            code = await loader.EnsureFundamentalsAsync(id, cancellationToken).WaitAsync(GetInstrumentHandler.LoadBudget, cancellationToken);
        }
        catch (TimeoutException)
        {
            code = "timeout";
        }

        if (code is not null)
        {
            notices.Add($"fundamentals:{code}");
        }

        var accounts = await AnnualAccountsView.LoadAsync(db, id, display, cancellationToken);
        var snapshot = await db.FundamentalSnapshots.AsNoTracking().FirstOrDefaultAsync(s => s.InstrumentId == id && s.Source == Source, cancellationToken);
        var classification = await db.InstrumentClassifications.AsNoTracking().FirstOrDefaultAsync(c => c.InstrumentId == id, cancellationToken);

        return Result.Ok(new FundamentalsDetailDto(
            instrument.Key,
            instrument.Name,
            accounts,
            snapshot is null ? null : new FundamentalsSnapshotDto(snapshot.MarketCap, snapshot.MarketCapCurrency, snapshot.MarketCapEur, snapshot.EnterpriseValue, snapshot.TrailingPe, snapshot.FinancialCurrency, snapshot.LastFiscalYearEnd, snapshot.NextEarningsDate, snapshot.Source, snapshot.FetchedAt),
            classification?.SectorKey,
            classification?.IndustryKey,
            classification?.Origin.ToString(),
            notices));
    }
}
