using Microsoft.Net.Http.Headers;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.Banking;

/// <summary>
/// The PSU headers of the request being served: who the person is at the bank's eyes (address and browser). Behind the ingress the address is the one the forwarded-headers
/// middleware resolved. A request with no address (a test host) yields nothing, so no header is sent rather than a made-up one.
/// </summary>
public sealed class HttpCurrentPsu(IHttpContextAccessor accessor) : ICurrentPsu
{
    public PsuContext? Current
    {
        get
        {
            var context = accessor.HttpContext;
            var ip = context?.Connection.RemoteIpAddress?.ToString();
            var headers = context?.Request.Headers;
            var userAgent = headers?[HeaderNames.UserAgent].ToString();
            if (string.IsNullOrEmpty(ip) || string.IsNullOrEmpty(userAgent))
            {
                return null;
            }

            return new PsuContext(
                ip,
                userAgent,
                Referer: NullIfEmpty(headers![HeaderNames.Referer].ToString()),
                Accept: NullIfEmpty(headers[HeaderNames.Accept].ToString()),
                AcceptCharset: NullIfEmpty(headers[HeaderNames.AcceptCharset].ToString()),
                AcceptEncoding: NullIfEmpty(headers[HeaderNames.AcceptEncoding].ToString()),
                AcceptLanguage: NullIfEmpty(headers[HeaderNames.AcceptLanguage].ToString()));
        }
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
