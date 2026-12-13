using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Hosting;

/// <summary>
/// Rate limits for sign-in. It is a global limiter partitioned by path, placed before authentication, because the OIDC callbacks are answered inside
/// the authentication middleware and never reach an endpoint-level limiter. The partition is the client address Front Door writes
/// (<c>X-Azure-ClientIP</c>), falling back to the socket address; the origin is also reachable directly, so this slows guessing and floods but does not stop a
/// determined client (set <c>Hosting:FrontDoorId</c>, so that the header is trusted only from our Front Door).
/// </summary>
public static class RateLimitingExtensions
{
    public static IServiceCollection AddSignInRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimitOptions>().BindConfiguration(RateLimitOptions.SectionName);
        services.AddOptions<RateLimiterOptions>().Configure<IOptions<AuthOptions>, IOptions<RateLimitOptions>>((limiter, auth, api) =>
        {
            var limits = api.Value;
            var authPerMinute = auth.Value.AuthRequestsPerMinute;
            var invitationsPerMinute = auth.Value.InvitationRequestsPerMinute;

            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                // Every /auth request, the provider callbacks included.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    IsSessionCheck(context)
                        // The session check and CSRF token of every page load have their own, wider window so that browsing does not eat the sign-in budget.
                        ? RateLimitPartition.GetFixedWindowLimiter("auth-session:" + ClientKey(context), _ => Window(limits.SessionChecksPerMinute))
                        : context.Request.Path.StartsWithSegments("/auth")
                            ? RateLimitPartition.GetFixedWindowLimiter("auth:" + ClientKey(context), _ => Window(authPerMinute))
                            : RateLimitPartition.GetNoLimiter("none")),
                // The bank's redirect: it consumes a single-use code and state, so it is limited like the sign-in callbacks.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.Request.Path.StartsWithSegments("/banking/callback")
                        ? RateLimitPartition.GetFixedWindowLimiter("banking:" + ClientKey(context), _ => Window(authPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")),
                // The OAuth endpoints of the MCP server (S9). Registration is the expensive one: it creates a client row for anyone who asks.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    HttpMethods.IsPost(context.Request.Method) && IsPath(context, "/oauth/register")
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
                        : RateLimitPartition.GetNoLimiter("none")),
                // The API (S11). A request can fall in several of these. The chain takes a permit from each window in order and gives none back when a later one refuses, so the narrow
                // windows come first: a client hammering a refused bank operation then spends only that window, not the general write budget of the person's other calls.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    IsBankOperation(context)
                        ? RateLimitPartition.GetFixedWindowLimiter("bank-ops:" + ClientKey(context), _ => Window(limits.BankOperationsPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    IsBulkChange(context)
                        ? RateLimitPartition.GetFixedWindowLimiter("bulk:" + ClientKey(context), _ => Window(limits.BulkChangesPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    HttpMethods.IsPost(context.Request.Method) && IsPath(context, "/api/market/instruments/lookup")
                        ? RateLimitPartition.GetFixedWindowLimiter("market-lookup:" + ClientKey(context), _ => Window(limits.MarketLookupsPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.Request.Path.StartsWithSegments("/api/oauth/consent")
                        ? RateLimitPartition.GetFixedWindowLimiter("consent:" + ClientKey(context), _ => Window(limits.ConsentPerMinute))
                        : RateLimitPartition.GetNoLimiter("none")),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    IsUnsafeApi(context)
                        ? RateLimitPartition.GetFixedWindowLimiter("api-write:" + ClientKey(context), _ => Window(limits.ApiWritePerMinute))
                        : RateLimitPartition.GetNoLimiter("none")));
            limiter.OnRejected = async (context, _) =>
            {
                // The window of the bucket that refused (an hourly one must not say "a minute").
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds)) : 60;
                context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
                await ProblemResponses.WriteAsync(context.HttpContext, StatusCodes.Status429TooManyRequests, "rate-limited");
            };
        });

        return services;
    }

    private static bool IsSessionCheck(HttpContext context) =>
        HttpMethods.IsGet(context.Request.Method)
        && (IsPath(context, "/auth/me") || IsPath(context, "/auth/csrf"));

    private static bool IsUnsafeApi(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method);

    private static bool IsBankOperation(HttpContext context) =>
        IsUnsafeApi(context) && (context.Request.Path.StartsWithSegments("/api/bank-connections") || context.Request.Path.StartsWithSegments("/api/connectors"));

    private static bool IsBulkChange(HttpContext context)
    {
        if (!HttpMethods.IsPost(context.Request.Method))
        {
            return false;
        }

        // Routing ignores a trailing slash, so the last segment is read without it: "/apply/" is "/apply".
        var path = context.Request.Path;
        var last = (path.Value ?? "").TrimEnd('/').Split('/')[^1].ToLowerInvariant();
        var changeSet = path.StartsWithSegments("/api/change-sets") && (last is "apply" or "undo" || path.StartsWithSegments("/api/change-sets/reclassify"));
        var rule = path.StartsWithSegments("/api/rules") && last is ("apply" or "apply-all");
        // Merging a category or tag re-points every movement under it.
        var merge = (path.StartsWithSegments("/api/categories") || path.StartsWithSegments("/api/tags")) && last is "merge";
        return changeSet || rule || merge;
    }

    /// <summary>The exact path, with or without a trailing slash and in any case: the router matches all of those, so the limiter must too.</summary>
    private static bool IsPath(HttpContext context, string path) =>
        context.Request.Path.StartsWithSegments(path, StringComparison.OrdinalIgnoreCase, out var rest) && rest.Value is null or "" or "/";

    private static bool IsInvitationEndpoint(HttpContext context) =>
        HttpMethods.IsPost(context.Request.Method)
        && (IsPath(context, "/auth/invitation") || IsPath(context, "/api/invitations"));

    private static FixedWindowRateLimiterOptions Window(int permitLimit, TimeSpan? window = null) =>
        new() { PermitLimit = permitLimit, Window = window ?? TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true };

    private static string ClientKey(HttpContext context) => ClientAddress.Of(context)?.ToString() ?? "unknown";
}
