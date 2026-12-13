namespace Mottainai.Web.Application.Market;

public interface IFxRateSource
{
    Task<IReadOnlyList<FxRatesDay>> GetLatestAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<FxRatesDay>> GetHistoryAsync(CancellationToken cancellationToken);
}
