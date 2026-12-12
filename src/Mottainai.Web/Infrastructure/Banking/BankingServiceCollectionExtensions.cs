using Mottainai.Web.Application.Banking;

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

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<IBankingSettings, BankingSettings>();
        builder.Services.AddScoped<ICurrentPsu, HttpCurrentPsu>();

        return builder;
    }
}
