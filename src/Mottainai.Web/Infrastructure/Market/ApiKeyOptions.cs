namespace Mottainai.Web.Infrastructure.Market;

/// <summary>The key of a source that needs one. It comes from Key Vault (<c>Market--Finnhub--ApiKey</c>) or user-secrets, never from the repository.</summary>
public sealed class ApiKeyOptions
{
    public string? ApiKey { get; set; }
}
