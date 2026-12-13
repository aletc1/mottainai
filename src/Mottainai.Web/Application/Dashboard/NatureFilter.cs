namespace Mottainai.Web.Application.Dashboard;

/// <summary>
/// Which part of the spending the "fixed, essential, discretionary, variable" split points at. <see cref="Unassigned"/> is spending in a category with no nature, plus the uncategorised debits: the same five parts as
/// <see cref="NatureSpending"/>.
/// </summary>
public enum NatureFilter
{
    Fixed,
    Essential,
    Discretionary,
    Variable,
    Unassigned,
}
