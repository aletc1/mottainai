using System.Globalization;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// The trading hours of the home markets, by market identifier code (the stock's <c>home_mic</c>). The defaults cover the markets INV-4 brought (US, the main European exchanges, Tokyo, Hong Kong, Sydney, Toronto, Seoul, Singapore, Auckland, Shanghai, Shenzhen, Taipei and India);
/// <c>Market:TradingHours:{MIC}</c> overrides or adds one without a release. A market with no row says "hours not available". There is no holiday calendar: a holiday looks like a trading day.
/// </summary>
public static class TradingHours
{
    private static readonly string[] UsMics = ["XNYS", "XNAS", "XNMS", "XNGS", "XNCM", "XASE", "ARCX", "BATS"];

    public static IReadOnlyDictionary<string, TradingSession> Defaults()
    {
        var table = new Dictionary<string, TradingSession>(StringComparer.OrdinalIgnoreCase);
        foreach (var mic in UsMics)
        {
            table[mic] = Day("America/New_York", "09:30", "16:00");
        }

        foreach (var mic in new[] { "XETR", "XPAR", "ALXP", "XAMS", "XMIL", "XSWX", "XBRU", "XWBO" })
        {
            table[mic] = Day(mic switch { "XETR" => "Europe/Berlin", "XPAR" or "ALXP" => "Europe/Paris", "XAMS" => "Europe/Amsterdam", "XMIL" => "Europe/Rome", "XSWX" => "Europe/Zurich", "XBRU" => "Europe/Brussels", _ => "Europe/Vienna" }, "09:00", "17:30");
        }

        foreach (var mic in new[] { "XMAD", "BMEX" })
        {
            table[mic] = Day("Europe/Madrid", "09:00", "17:35");
        }

        table["XLON"] = Day("Europe/London", "08:00", "16:30");
        table["XLIS"] = Day("Europe/Lisbon", "08:00", "16:30");
        table["XSTO"] = Day("Europe/Stockholm", "09:00", "17:30");
        table["XCSE"] = Day("Europe/Copenhagen", "09:00", "17:00");
        table["XHEL"] = Day("Europe/Helsinki", "10:00", "18:30");
        table["XOSL"] = Day("Europe/Oslo", "09:00", "16:20");

        table["XTKS"] = Day("Asia/Tokyo", "09:00", "15:30", "11:30", "12:30");
        table["XHKG"] = Day("Asia/Hong_Kong", "09:30", "16:00", "12:00", "13:00");
        table["XASX"] = Day("Australia/Sydney", "10:00", "16:00");
        table["XNZE"] = Day("Pacific/Auckland", "10:00", "16:45");
        table["XTSE"] = Day("America/Toronto", "09:30", "16:00");
        table["XTSX"] = Day("America/Toronto", "09:30", "16:00");
        table["XKRX"] = Day("Asia/Seoul", "09:00", "15:30");
        table["XKOS"] = Day("Asia/Seoul", "09:00", "15:30");
        table["XSES"] = Day("Asia/Singapore", "09:00", "17:00", "12:00", "13:00");
        table["XSHG"] = Day("Asia/Shanghai", "09:30", "15:00", "11:30", "13:00");
        table["XSHE"] = Day("Asia/Shanghai", "09:30", "15:00", "11:30", "13:00");
        table["XTAI"] = Day("Asia/Taipei", "09:00", "13:30");
        table["XBOM"] = Day("Asia/Kolkata", "09:15", "15:30");
        table["XNSE"] = Day("Asia/Kolkata", "09:15", "15:30");

        return table;
    }

    public static TradingSession Day(string zone, string open, string close, string? breakStart = null, string? breakEnd = null) =>
        new(MarketTimeZones.Resolve(zone), Time(open), Time(close), breakStart is null ? null : Time(breakStart), breakEnd is null ? null : Time(breakEnd));

    private static TimeOnly Time(string value) => TimeOnly.Parse(value, CultureInfo.InvariantCulture);
}
