using DispatchR.Extensions;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Application.Commands.BankConnections;
using Mottainai.Web.Application.Tenancy;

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
        // Before classification: a card's bill must be linked before transfers are paired, or it could take an unrelated credit with it.
        services.AddScoped<IPostSyncStep, CardSettlementStep>();
        services.AddScoped<IPostSyncStep, ClassificationStep>();

        // Imported credit cards (docs/credit-cards.md).
        services.AddScoped<CardChargeLinker>();

        // Classification (S8): the services every entry point (the SPA, S9's MCP server and the post-sync hook) shares.
        services.AddScoped<ClassificationLoader>();
        services.AddScoped<TransactionScanner>();
        services.AddScoped<ChangePlanner>();
        services.AddScoped<ChangeSetService>();
        services.AddScoped<RuleNormalizer>();
        services.AddScoped<PlanPresenter>();
        services.AddScoped<TenantToday>();
        services.AddScoped<NodeTotals>();
        services.AddScoped<ManualChangeValidator>();

        return services;
    }
}
