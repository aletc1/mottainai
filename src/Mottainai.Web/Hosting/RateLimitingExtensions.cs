using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Hosting;

/// <summary>
/// Rate limits for sign-in. It is a global limiter partitioned by path, placed before authentication, because the OIDC callbacks are answered inside
/// the authentication middleware and never reach an endpoint-level limiter. The partition is the client address Front Door writes
/// (<c>X-Azure-ClientIP</c>), falling back to the socket address; the origin is also reachable directly, so this slows guessing and floods but does not stop a
/// determined client (S11 enforces the Front Door id).
/// </summary>
public static class RateLimitingExtensions
{
    public static IServiceCollection AddSignInRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<AuthOptions>>((limiter, auth) =>
        {
            var authPerMinute = auth.Value.AuthRequestsPerMinute;
            var invitationsPerMinute = auth.Value.InvitationRequestsPerMinute;

            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                // Every /auth request, the provider callbacks included.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.Request.Path.StartsWithSegments("/auth")
                        ? RateLimitPartition.GetFixedWindowLimiter("auth:" + ClientKey(context), _ => Window(authPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")),
                // The bank's redirect: it consumes a single-use code and state, so it is limited like the sign-in callbacks.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.Request.Path.StartsWithSegments("/banking/callback")
                        ? RateLimitPartition.GetFixedWindowLimiter("banking:" + ClientKey(context), _ => Window(authPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")),
                // The OAuth endpoints of the MCP server (S9). Registration is the expensive one: it creates a client row for anyone who asks.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    HttpMethods.IsPost(context.Request.Method) && context.Request.Path.Equals("/oauth/register", StringComparison.OrdinalIgnoreCase)
                        ? RateLimitPartition.GetFixedWindowLimiter("oauth-register:" + ClientKey(context), _ => Window(20, TimeSpan.FromHours(1)))
                        : context.Request.Path.StartsWithSegments("/oauth/authorize")
                            ? RateLimitPartition.GetFixedWindowLimiter("oauth-authorize:" + ClientKey(context), _ => Window(60))
                            // Token, revoke and discovery are called by Claude's backend, whose few egress addresses are shared by every Claude user: a per-address window
                            // would throttle unrelated families. Their abuse is limited elsewhere (single-use codes, rotating refresh tokens, per-connection limits).
                            : context.Request.Path.StartsWithSegments("/oauth") || context.Request.Path.StartsWithSegments("/.well-known")
                                ? RateLimitPartition.GetFixedWindowLimiter("oauth-backend:" + ClientKey(context), _ => Window(1200))
                                : RateLimitPartition.GetNoLimiter("none")),
                // Creating and previewing invitations is tighter: a token must not be guessable by trying.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    IsInvitationEndpoint(context)
                        ? RateLimitPartition.GetFixedWindowLimiter("invitations:" + ClientKey(context), _ => Window(invitationsPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")));
            limiter.OnRejected = async (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await ProblemResponses.WriteAsync(context.HttpContext, StatusCodes.Status429TooManyRequests, "rate-limited");
            };
        });

        return services;
    }

    private static bool IsInvitationEndpoint(HttpContext context) =>
        HttpMethods.IsPost(context.Request.Method)
        && (context.Request.Path.Equals("/auth/invitation", StringComparison.OrdinalIgnoreCase) || context.Request.Path.Equals("/api/invitations", StringComparison.OrdinalIgnoreCase));

    private static FixedWindowRateLimiterOptions Window(int permitLimit, TimeSpan? window = null) =>
        new() { PermitLimit = permitLimit, Window = window ?? TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true };

    private static string ClientKey(HttpContext context) => ClientAddress.Of(context)?.ToString() ?? "unknown";
}
