namespace Mottainai.Web.Application.Market;

public interface ICompanyProfileSource
{
    string Source { get; }

    /// <summary>The profile, or <c>null</c> when the source does not know the instrument.</summary>
    Task<CompanyProfile?> GetProfileAsync(string isin, string? symbol, CancellationToken cancellationToken);
}
