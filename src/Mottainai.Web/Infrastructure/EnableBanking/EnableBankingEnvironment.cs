namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>Which kind of Enable Banking application a connector is. Both talk to the same base URL.</summary>
public enum EnableBankingEnvironment
{
    Sandbox,
    Production,
}
