using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.Web.Infrastructure;

public static class InfrastructureHostBuilderExtensions
{
    /// <summary>Name of the PostgreSQL database resource declared in the AppHost; also the connection string key.</summary>
    public const string DatabaseName = "mottainaidb";

    /// <summary>
    /// Registers the Enable Banking client and the PostgreSQL data source. The Aspire client integration also adds the PostgreSQL health check,
    /// telemetry and the connection string taken from <c>ConnectionStrings:mottainaidb</c>.
    /// <para>
    /// A connection string with a password (local development, tests) connects with it. One without a password (Azure)
    /// gets a Microsoft Entra access token as the password, taken from the managed identity named by
    /// <c>AZURE_CLIENT_ID</c>; the server has password authentication disabled, so there is no secret to store.
    /// </para>
    /// </summary>
    public static IHostApplicationBuilder AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddAzureNpgsqlDataSource(DatabaseName);
        builder.AddEnableBanking();

        return builder;
    }
}
