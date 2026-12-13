using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// SEC EDGAR's fair-access rules: a User-Agent that identifies the requester with a contact address, and at most 10 requests a second. The contact comes only from the local
/// user-secret <c>MarketTools:Sec:UserAgent</c> (it is never committed, printed or written to a report); without it the probe stops before the first call.
/// </summary>
internal static class SecSource
{
    public const string UserAgentKey = "MarketTools:Sec:UserAgent";
    public const string TickersUrl = "https://www.sec.gov/files/company_tickers_exchange.json";
    public const string SubmissionsZipUrl = "https://www.sec.gov/Archives/edgar/daily-index/bulkdata/submissions.zip";
    public const string CompanyFactsZipUrl = "https://www.sec.gov/Archives/edgar/daily-index/xbrl/companyfacts.zip";

    /// <summary>8 a second: under the 10 a second the SEC allows, with room for the retry of a refused call.</summary>
    public const double RequestsPerSecond = 8;

    public static SourceClient? Create(IServiceProvider services)
    {
        var userAgent = services.GetRequiredService<IConfiguration>()[UserAgentKey];
        if (string.IsNullOrWhiteSpace(userAgent) || !userAgent.Contains('@', StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"The SEC needs a User-Agent with a contact address. Set it once (it stays in user-secrets, never in the repository):");
            Console.Error.WriteLine($"  dotnet user-secrets set {UserAgentKey} \"<name of the project> <contact address>\" --project src/Mottainai.Web");

            return null;
        }

        return new SourceClient("sec", userAgent, RequestsPerSecond);
    }

    public static string DataUrl(string path) => $"https://data.sec.gov/{path}";

    public static string Cik10(long cik) => cik.ToString("D10", System.Globalization.CultureInfo.InvariantCulture);
}
