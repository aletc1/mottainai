namespace Mottainai.Web.Application.Market;

public interface IXetraInstrumentSource
{
    Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken);
}
