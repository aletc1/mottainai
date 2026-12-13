namespace Mottainai.Web.Application.Market;

/// <summary>The few market settings the API reports to an administrator.</summary>
public interface IMarketSettings
{
    bool AllowPersonalUseSources { get; }
}
