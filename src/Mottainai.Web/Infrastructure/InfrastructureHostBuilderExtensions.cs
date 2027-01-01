using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Infrastructure.Cards;
using Mottainai.Web.Application;
using Mottainai.Web.Application.Abstractions;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Infrastructure.Banking;
using Mottainai.Web.Infrastructure.Classification;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using Mottainai.Web.Infrastructure.Persistence;
using Mottainai.Web.Infrastructure.Security;
using Mottainai.Web.Infrastructure.Tenancy;
using Npgsql;

namespace Mottainai.Web.Infrastructure;

public static class InfrastructureHostBuilderExtensions
{
    /// <summary>Name of the PostgreSQL database resource declared in the AppHost; also the connection string key.</summary>
    public const string DatabaseName = "mottainaidb";

    /// <summary>
    /// Registers the database, tenancy, IBAN hashing and the Enable Banking client. The Aspire client integration also adds the PostgreSQL
    /// health check, telemetry and the connection string taken from <c>ConnectionStrings:mottainaidb</c>.
    /// <para>
    /// A connection string with a password (local development, tests) connects with it. One without a password (Azure)
    /// gets a Microsoft Entra access token as the password, taken from the managed identity named by
    /// <c>AZURE_CLIENT_ID</c>; the server has password authentication disabled, so there is no secret to store.
    /// </para>
    /// </summary>
    public static IHostApplicationBuilder AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddPersistence();
        builder.AddIbanHashing();
        builder.AddEnableBanking();
        builder.AddBankingSettings();
        builder.AddClassificationSettings();
        builder.AddMarketSources();
        builder.Services.AddMarketRefresh(
            schedulerEnabled: builder.Configuration.GetValue("Market:SchedulerEnabled", true),
            workerEnabled: builder.Configuration.GetValue("Market:WorkerEnabled", true));

        return builder;
    }

    public static IHostApplicationBuilder AddClassificationSettings(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOptions<ClassificationOptions>().Bind(builder.Configuration.GetSection(ClassificationOptions.SectionName));
        builder.Services.AddSingleton<IClassificationSettings, ClassificationSettings>();
        builder.Services.AddSingleton<ICardStatementReader, ExcelCardStatementReader>();

        return builder;
    }

    /// <summary>
    /// The data source, the DbContext and the tenant scope. This is all the <c>migrate</c> verb needs: it must not require the IBAN key
    /// or the Enable Banking apps.
    /// </summary>
    public static IHostApplicationBuilder AddPersistence(this IHostApplicationBuilder builder)
    {
        builder.AddAzureNpgsqlDataSource(DatabaseName);

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<AmbientTenantContext>();
        builder.Services.AddSingleton<ITenantContext>(sp => sp.GetRequiredService<AmbientTenantContext>());
        builder.Services.AddSingleton<ITenantScopeFactory>(sp => sp.GetRequiredService<AmbientTenantContext>());

        builder.Services.AddDbContext<MottainaiDbContext>((sp, options) =>
            options.UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>())
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetServices<IInterceptor>()));
        builder.Services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<MottainaiDbContext>());

        return builder;
    }

    /// <summary>
    /// The HMAC key for IBANs is required: a bad or missing key stops the application at start-up. In Azure it comes from Key Vault
    /// (<c>KeyVault:Uri</c>, with the app's managed identity); locally from user-secrets or a throwaway value in appsettings.Development.json.
    /// </summary>
    public static IHostApplicationBuilder AddIbanHashing(this IHostApplicationBuilder builder)
    {
        var vaultUri = builder.Configuration["KeyVault:Uri"];
        if (!string.IsNullOrWhiteSpace(vaultUri))
        {
            builder.Configuration.AddAzureKeyVault(
                new Uri(vaultUri),
                new DefaultAzureCredential(),
                new Azure.Extensions.AspNetCore.Configuration.Secrets.AzureKeyVaultConfigurationOptions { Manager = new AppKeyVaultSecretManager() });
        }

        builder.Services.AddOptions<IbanHashOptions>()
            .Bind(builder.Configuration.GetSection(IbanHashOptions.SectionName))
            .Validate(options => IsValidKey(options.HmacKey), "Iban:HmacKey must be base64 and at least 32 bytes.")
            .ValidateOnStart();
        builder.Services.AddSingleton<IIbanHasher, HmacIbanHasher>();

        return builder;
    }

    private static bool IsValidKey(string? key)
    {
        try
        {
            HmacIbanHasher.DecodeKey(key);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
