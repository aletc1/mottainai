namespace Mottainai.Web.Application.Market;

/// <summary>
/// The fiscal year a period end belongs to: the calendar year of the end date, except an end in the first days of January, which is the previous year (a 52 or 53-week year drifts by days
/// around 31 December). A March year end (Japan) is the year it ends in. The same company-year must always get the same number whatever drift its end date shows, so that a year is never
/// stored twice.
/// </summary>
public static class FiscalYears
{
    public const int DriftDays = 7;

    public static int Of(DateOnly periodEnd) => periodEnd.Month == 1 && periodEnd.Day <= DriftDays ? periodEnd.Year - 1 : periodEnd.Year;
}
