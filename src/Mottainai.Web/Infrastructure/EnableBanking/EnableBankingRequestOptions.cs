using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>What the client tells the handlers of its pipeline about a request, so they can log the endpoint name instead of the URL.</summary>
public static class EnableBankingRequestOptions
{
    public static readonly HttpRequestOptionsKey<string> Operation = new("mottainai.eb.operation");

    public static readonly HttpRequestOptionsKey<AspspRef> Aspsp = new("mottainai.eb.aspsp");
}
