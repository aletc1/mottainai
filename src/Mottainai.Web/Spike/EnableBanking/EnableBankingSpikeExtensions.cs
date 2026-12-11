namespace Mottainai.Web.Spike.EnableBanking;

public static class EnableBankingSpikeExtensions
{
    /// <summary>
    /// Registers the spike services in every environment: the endpoints answer 404 outside Development, but their
    /// constructors still need to resolve before the request can be refused.
    /// </summary>
    public static IHostApplicationBuilder AddEnableBankingSpike(this IHostApplicationBuilder builder)
    {
        builder.Services.AddDataProtection();
        builder.Services.AddOptions<SpikeOptions>()
            .Bind(builder.Configuration.GetSection(SpikeOptions.SectionName))
            .PostConfigure(options => options.DataPath ??= Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", ".spike-data")));

        builder.Services.AddSingleton<SpikeStateProtector>();
        builder.Services.AddSingleton<SpikeSessionStore>();
        builder.Services.AddTransient<SpikeDumper>();
        builder.Services.AddTransient<SpikeCallbackHandler>();

        return builder;
    }
}
