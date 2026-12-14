namespace Mottainai.Web.Application.Market;

/// <summary>Börse Frankfurt's "All tradable instruments" file: the same layout as Xetra's, with the foreign shares Xetra does not list (Tokyo, Hong Kong, Sydney…).</summary>
public interface IFrankfurtInstrumentSource
{
    Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken);
}
