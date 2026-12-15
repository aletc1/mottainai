namespace Mottainai.Web.Application.Market.Checks;

/// <summary>What a check says. <c>NoData</c> is "Sin datos" and is never <c>Ok</c>; <c>NotApplicable</c> is a check that does not apply to this company (a bank's debt, a payout with no dividend is <c>Info</c>).</summary>
public enum CheckLevel
{
    Ok,
    Warn,
    Alert,
    Info,
    NoData,
    NotApplicable,
}
