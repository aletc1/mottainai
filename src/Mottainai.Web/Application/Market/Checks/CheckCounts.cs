namespace Mottainai.Web.Application.Market.Checks;

/// <summary>How many checks of a set are at each level. "Not applicable" is not counted: it is not a result.</summary>
public sealed record CheckCounts(int Alerts, int Warnings, int Ok, int Info, int NoData)
{
    public static readonly CheckCounts Empty = new(0, 0, 0, 0, 0);

    public int Total => Alerts + Warnings + Ok + Info + NoData;

    public static CheckCounts Of(IEnumerable<CheckLevel> levels)
    {
        int alerts = 0, warnings = 0, ok = 0, info = 0, noData = 0;
        foreach (var level in levels)
        {
            switch (level)
            {
                case CheckLevel.Alert:
                    alerts++;
                    break;
                case CheckLevel.Warn:
                    warnings++;
                    break;
                case CheckLevel.Ok:
                    ok++;
                    break;
                case CheckLevel.Info:
                    info++;
                    break;
                case CheckLevel.NoData:
                    noData++;
                    break;
            }
        }

        return new CheckCounts(alerts, warnings, ok, info, noData);
    }
}
