using Microsoft.AspNetCore.HttpOverrides;

namespace Mottainai.Web.Hosting;

/// <summary>
/// HTTPS-only behaviour behind the Azure Container Apps ingress. The ingress terminates TLS, redirects HTTP to HTTPS
/// (<c>allowInsecure: false</c>) and forwards plain HTTP to the container, so the app only knows the original scheme
/// from <c>X-Forwarded-Proto</c>. Without that, <c>Request.IsHttps</c> is false and HSTS would never be emitted.
/// </summary>
public static class TransportSecurityExtensions
{
    public static IServiceCollection AddTransportSecurity(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // The default only trusts loopback. The ingress reaches the container from addresses of the environment's
            // subnet, which cannot be listed in advance. This is safe because the container is not reachable except
            // through the ingress (no public IP, ingress is the only entry), and it is what Microsoft documents for
            // Container Apps.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(730);

            // Names below this host only. The preload list is a one-way door for the apex of the parent domain, which is shared with other
            // applications and not ours to bind: never opt in from here.
            options.IncludeSubDomains = true;
            options.Preload = false;
        });

        return services;
    }

    /// <summary>
    /// Applies the forwarded headers everywhere, and HSTS outside Development. There is deliberately no
    /// <c>UseHttpsRedirection</c>: the ingress redirects, and behind it the app only ever sees HTTP.
    /// </summary>
    public static WebApplication UseTransportSecurity(this WebApplication app)
    {
        app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        return app;
    }
}
