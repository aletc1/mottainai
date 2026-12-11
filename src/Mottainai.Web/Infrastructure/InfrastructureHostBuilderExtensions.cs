using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.Web.Infrastructure;

public static class InfrastructureHostBuilderExtensions
{
    /// <summary>Name of the PostgreSQL database resource declared in the AppHost; also the connection string key.</summary>
    public const string DatabaseName = "mottainaidb";

    /// <summary>
    /// Registers the Enable Banking client and the PostgreSQL data source. The Aspire client integration also adds the PostgreSQL health check,
    /// telemetry and the connection string taken from <c>ConnectionStrings:mottainaidb</c>.
    /// </summary>
    public static IHostApplicationBuilder AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddNpgsqlDataSource(DatabaseName);
        builder.AddEnableBanking();

        return builder;
    }
}
