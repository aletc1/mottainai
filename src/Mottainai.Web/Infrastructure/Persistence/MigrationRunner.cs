using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Mottainai.Web.Infrastructure.Persistence.Seeds;

namespace Mottainai.Web.Infrastructure.Persistence;

/// <summary>
/// <c>dotnet Mottainai.Web.dll migrate</c>: applies the EF Core migrations and the reference-data seeds, then exits. It runs in the
/// pipeline (a Container Apps Job inside the VNet, because the database is private) and locally through the AppHost, never at web
/// start-up: the application's database role has no DDL rights. Every step is idempotent.
/// </summary>
public static partial class MigrationRunner
{
    public const string Verb = "migrate";

    /// <summary>Configuration key: the role to <c>SET ROLE</c> to when connecting (the owner role in Azure; unset locally).</summary>
    public const string RoleSetting = "Migrations:Role";

    public static async Task<int> RunAsync(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.AddServiceDefaults();
        builder.AddPersistence();

        var role = builder.Configuration[RoleSetting];
        if (!string.IsNullOrWhiteSpace(role))
        {
            builder.Services.AddSingleton<IInterceptor>(new SetRoleConnectionInterceptor(role));
        }

        using var host = builder.Build();
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(MigrationRunner));

        try
        {
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

            await db.Database.MigrateAsync();
            await AppRoleGrants.ApplyAsync(db);
            var mccRanges = await MccSeeder.ApplyAsync(db);
            var seedRules = await SeedRuleBackfill.ApplyAsync(host.Services);

            LogDone(logger, mccRanges, seedRules);
            return 0;
        }
#pragma warning disable CA1031 // A job must turn any failure into a non-zero exit code.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailed(logger, exception);
            return 1;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrations applied; {MccRanges} MCC ranges in the map, {SeedRules} seed rules added to existing families.")]
    private static partial void LogDone(ILogger logger, int mccRanges, int seedRules);

    [LoggerMessage(Level = LogLevel.Error, Message = "Migration failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
