namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// Why a company moved in a list: its <c>Score</c> changed (or others' did), it fails a <c>Filter</c> rule, a figure it needs is missing (<c>Data</c>), or the screen's <c>Params</c> changed since the last run
/// (every movement of such a run carries this one, with the original reason in the detail).
/// </summary>
public enum FocusReason
{
    Score,
    Filter,
    Data,
    Params,
}
