using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.EnableBanking;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

public class EnableBankingOptionsTests
{
    [Fact]
    public void Options_WithoutApps_AreValid()
    {
        Load([]).Apps.ShouldBeEmpty();
    }

    [Fact]
    public void Options_BindTheAppsAndTheEnvironment()
    {
        var options = Load(new Dictionary<string, string?>
        {
            ["EnableBanking:Apps:0:Name"] = "alex-1",
            ["EnableBanking:Apps:0:AppId"] = "id",
            ["EnableBanking:Apps:0:PrivateKeyPath"] = "~/k.pem",
            ["EnableBanking:Apps:0:Environment"] = "production",
        });

        var app = options.Apps.ShouldHaveSingleItem();
        app.Environment.ShouldBe(EnableBankingEnvironment.Production);
        options.Find("alex-1").ShouldBeSameAs(app);
        options.Find("other").ShouldBeNull();
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("a/b")]
    [InlineData("")]
    public void Options_RejectNamesThatAreNotSafeFolderNames(string name)
    {
        Should.Throw<OptionsValidationException>(() => Load(new Dictionary<string, string?>
        {
            ["EnableBanking:Apps:0:Name"] = name,
            ["EnableBanking:Apps:0:AppId"] = "id",
            ["EnableBanking:Apps:0:PrivateKeyPath"] = "k.pem",
        }));
    }

    [Fact]
    public void Options_RejectDuplicateNames()
    {
        Should.Throw<OptionsValidationException>(() => Load(new Dictionary<string, string?>
        {
            ["EnableBanking:Apps:0:Name"] = "a",
            ["EnableBanking:Apps:0:AppId"] = "id",
            ["EnableBanking:Apps:0:PrivateKeyPath"] = "k.pem",
            ["EnableBanking:Apps:1:Name"] = "a",
            ["EnableBanking:Apps:1:AppId"] = "id2",
            ["EnableBanking:Apps:1:PrivateKeyPath"] = "k2.pem",
        }));
    }

    private static EnableBankingOptions Load(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddEnableBanking();
        using var host = builder.Build();

        return host.Services.GetRequiredService<IOptions<EnableBankingOptions>>().Value;
    }
}
