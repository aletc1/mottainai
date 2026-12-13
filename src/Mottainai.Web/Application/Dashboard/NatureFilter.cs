namespace Mottainai.Web.Application.Dashboard;

/// <summary>
/// Which part of the spending the "fixed, essential, discretionary" split points at. <see cref="Unassigned"/> is spending in a category with no nature, plus the uncategorised debits: the same four parts as
/// <see cref="NatureSpending"/>.
/// </summary>
public enum NatureFilter
{
    Fixed,
    Essential,
    Discretionary,
    Unassigned,
}
