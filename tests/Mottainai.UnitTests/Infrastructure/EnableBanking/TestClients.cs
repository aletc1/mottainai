using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking;

/// <summary>Builds the raw client over a stub handler, signing with a throwaway PEM key like development does.</summary>
internal static class TestClients
{
    public static readonly BankConnector Connector = new("app-id-1", "test");

    public static readonly BankCall Call = new(Connector, new AspspRef("Test Bank", "ES"));

    public static EnableBankingClient Create(HttpMessageHandler handler, TestKeys keys, TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        var options = Options.Create(new EnableBankingOptions
        {
            Apps = [new EnableBankingAppOptions { Name = "test", AppId = "app-id-1", PrivateKeyPath = keys.PrivateKeyPath }],
        });

        return new EnableBankingClient(
            new HttpClient(handler) { BaseAddress = new Uri(EnableBankingServiceCollectionExtensions.BaseUrl) },
            new EnableBankingJwtProvider(new PemJwtSigner(options), clock),
            clock);
    }
}
