using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Infrastructure.Banking;

namespace Mottainai.UnitTests.Infrastructure.Banking;

public class HttpCurrentPsuTests
{
    private static HttpCurrentPsu For(HttpContext? context) => new(new HttpContextAccessor { HttpContext = context });

    private static DefaultHttpContext Request(string? socket, string? azureClientIp, string? userAgent)
    {
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        if (socket is not null)
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(socket);
        }

        if (azureClientIp is not null)
        {
            context.Request.Headers["X-Azure-ClientIP"] = azureClientIp;
        }

        if (userAgent is not null)
        {
            context.Request.Headers.UserAgent = userAgent;
        }

        context.Request.Headers.AcceptLanguage = "es-ES";

        return context;
    }

    [Fact]
    public void BehindFrontDoor_TheAddressIsThePersonsAndNotTheProxys()
    {
        var psu = For(Request(socket: "10.0.0.7", azureClientIp: "203.0.113.9", userAgent: "Mozilla/5.0")).Current;

        psu.ShouldNotBeNull();
        psu.IpAddress.ShouldBe("203.0.113.9");
        psu.UserAgent.ShouldBe("Mozilla/5.0");
        psu.AcceptLanguage.ShouldBe("es-ES");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-address")]
    public void WithoutAUsableFrontDoorHeader_TheSocketAddressIsUsed(string? header) =>
        For(Request(socket: "198.51.100.4", azureClientIp: header, userAgent: "Mozilla/5.0")).Current!.IpAddress.ShouldBe("198.51.100.4");

    [Theory]
    [InlineData("our-profile", "203.0.113.9")]
    [InlineData("OUR-PROFILE", "203.0.113.9")]
    [InlineData("another-profile", "10.0.0.7")]
    [InlineData(null, "10.0.0.7")]
    public void WhenTheFrontDoorIdIsConfigured_TheHeaderIsTrustedOnlyFromThatFrontDoor(string? sentId, string expected)
    {
        var context = Request(socket: "10.0.0.7", azureClientIp: "203.0.113.9", userAgent: "Mozilla/5.0");
        context.RequestServices = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [Mottainai.Web.Hosting.ClientAddress.ConfigurationKey] = "our-profile" }).Build())
            .BuildServiceProvider();
        if (sentId is not null)
        {
            context.Request.Headers["X-Azure-FDID"] = sentId;
        }

        For(context).Current!.IpAddress.ShouldBe(expected);
    }

    [Fact]
    public void WithNoAddressOrNoBrowser_NothingIsSentRatherThanMadeUp()
    {
        For(Request(socket: null, azureClientIp: null, userAgent: "Mozilla/5.0")).Current.ShouldBeNull();
        For(Request(socket: "198.51.100.4", azureClientIp: null, userAgent: null)).Current.ShouldBeNull();
        For(null).Current.ShouldBeNull();
    }

    [Fact]
    public void ThePsuNeverPrintsItsAddress() => For(Request("198.51.100.4", null, "Mozilla/5.0")).Current!.ToString().ShouldBe("PsuContext");
}
