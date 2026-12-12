using DispatchR.Extensions;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Application.Commands.BankConnections;

namespace Mottainai.Web.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>Registers every request handler found in this assembly with the DispatchR mediator.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddDispatchR(cfg => cfg.Assemblies.Add(typeof(ApplicationServiceCollectionExtensions).Assembly));

        // Shared by several handlers, so they are not found by the handler scan.
        services.AddMemoryCache();
        services.AddScoped<AspspCatalog>();
        services.AddScoped<AuthorisationStarter>();
        services.AddScoped<AccountImporter>();
        services.AddScoped<ConnectionImporter>();
        services.AddScoped<UnattendedBudget>();
        services.AddScoped<IPostSyncPipeline, PostSyncPipeline>();
        services.AddScoped<IPostSyncStep, MovementTypeStep>();

        return services;
    }
}
