using System.Net;

namespace Mottainai.Web.Hosting;

/// <summary>
/// The address of the person making a request. Behind Front Door and the ingress the socket (and what the forwarded-headers middleware makes of it) is a proxy, not the person: Front Door
/// writes the person's address in <c>X-Azure-ClientIP</c>. The origin is also reachable directly, so this is for slowing floods and for the bank's own audit, not for trust decisions.
/// </summary>
public static class ClientAddress
{
    public static IPAddress? Of(HttpContext context) =>
        IPAddress.TryParse(context.Request.Headers["X-Azure-ClientIP"].ToString(), out var forwarded) ? forwarded : context.Connection.RemoteIpAddress;
}
