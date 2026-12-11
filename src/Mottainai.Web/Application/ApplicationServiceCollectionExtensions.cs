using DispatchR.Extensions;

namespace Mottainai.Web.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>Registers every request handler found in this assembly with the DispatchR mediator.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddDispatchR(cfg => cfg.Assemblies.Add(typeof(ApplicationServiceCollectionExtensions).Assembly));

        return services;
    }
}
