using System.Net;

namespace Mottainai.Web.Hosting;

/// <summary>
/// The address of the person making a request. Behind Front Door and the ingress the socket (and what the forwarded-headers middleware makes of it) is a proxy, not the person: Front Door
/// writes the person's address in <c>X-Azure-ClientIP</c>. The origin is also reachable directly, where anybody can send that header, so when <c>Hosting:FrontDoorId</c> is set the header is
/// trusted only on a request that carries the same <c>X-Azure-FDID</c> (the id of our Front Door profile; the S11 hardening makes the origin refuse anything else). It is for slowing floods and
/// for the bank's own audit of who was present, not for an access decision.
/// </summary>
public static class ClientAddress
{
    public const string ConfigurationKey = "Hosting:FrontDoorId";

    public static IPAddress? Of(HttpContext context)
    {
        var expected = context.RequestServices.GetService<IConfiguration>()?[ConfigurationKey];
        var fromFrontDoor = string.IsNullOrWhiteSpace(expected) || string.Equals(context.Request.Headers["X-Azure-FDID"].ToString(), expected, StringComparison.OrdinalIgnoreCase);

        return fromFrontDoor && IPAddress.TryParse(context.Request.Headers["X-Azure-ClientIP"].ToString(), out var forwarded) ? forwarded : context.Connection.RemoteIpAddress;
    }
}
