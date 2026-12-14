using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.MarketTools;

/// <summary>The market sources of the web application, without the web application: the same clients, pacing and keys (user-secrets).</summary>
internal static class ToolHost
{
    public static ServiceProvider BuildServices(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = args, EnvironmentName = "Development" });
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.AddMarketSources();

        return builder.Services.BuildServiceProvider();
    }

    public static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Mottainai.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    /// <summary>Git-ignored folder at the repository root where raw responses and the local reference values live. Nothing in it is ever committed.</summary>
    public static string DataFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Mottainai.slnx")))
            {
                return Directory.CreateDirectory(Path.Combine(directory.FullName, ".market-data")).FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
