using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Infrastructure.Banking.Import;
using Mottainai.Web.Infrastructure.Banking.Sync;

namespace Mottainai.Web.Infrastructure.Banking;

public static class BankingServiceCollectionExtensions
{
    public static IHostApplicationBuilder AddBankingSettings(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOptions<BankingOptions>()
            .Bind(builder.Configuration.GetSection(BankingOptions.SectionName))
            .Validate(options => options.DefaultConnectorCapacity is >= 1 and <= 100, "Banking:DefaultConnectorCapacity must be between 1 and 100.")
            .Validate(options => options.CallbackUrl is null || Uri.TryCreate(options.CallbackUrl, UriKind.Absolute, out _), "Banking:CallbackUrl must be an absolute URL.")
            .ValidateOnStart();

        builder.Services.AddOptions<ImportOptions>().Bind(builder.Configuration.GetSection(ImportOptions.SectionName));
        builder.Services.AddOptions<SyncOptions>().Bind(builder.Configuration.GetSection(SyncOptions.SectionName));
        builder.Services.AddSingleton<ISyncSettings, SyncSettings>();
        builder.Services.AddSingleton<SyncWindowService>();
        if (builder.Configuration.GetValue($"{SyncOptions.SectionName}:{nameof(SyncOptions.Enabled)}", true))
        {
            builder.Services.AddHostedService<SyncScheduler>();
        }
        builder.Services.AddSingleton<ImportSignal>();
        builder.Services.AddSingleton<IImportSignal>(sp => sp.GetRequiredService<ImportSignal>());
        builder.Services.AddSingleton<ImportQueueProcessor>();
        if (builder.Configuration.GetValue($"{ImportOptions.SectionName}:{nameof(ImportOptions.WorkerEnabled)}", true))
        {
            builder.Services.AddHostedService<ImportWorker>();
        }

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<IBankingSettings, BankingSettings>();
        builder.Services.AddScoped<ICurrentPsu, HttpCurrentPsu>();

        return builder;
    }
}
