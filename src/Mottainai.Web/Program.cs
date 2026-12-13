using System.Text.Json.Serialization;
using Mottainai.Web.Application;
using Mottainai.Web.Hosting;
using Mottainai.Web.Infrastructure;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.OAuth;
using Mottainai.Web.Infrastructure.Persistence;
using Mottainai.Web.Mcp;

// "migrate" applies the database migrations and seeds and exits; it does not start the web host.
if (args is [MigrationRunner.Verb, ..])
{
    return await MigrationRunner.RunAsync(args[1..]);
}

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddInfrastructure();
builder.AddAuthenticationAndSessions();
builder.AddOAuthServer();
builder.Services.AddApplication();
builder.Services.AddFamilyMcpServer();

builder.Services.AddTransportSecurity();
builder.Services.AddSignInRateLimiting();
builder.Services.AddControllers(options =>
    {
        // Third layer of CSRF protection: every unsafe action needs the antiforgery token (header X-XSRF-TOKEN), after the Origin and custom-header checks.
        options.Filters.Add<AntiforgeryFilter>();
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.Configure<RouteOptions>(options => options.ConstraintMap[MarketKeyRouteConstraint.Name] = typeof(MarketKeyRouteConstraint));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseTransportSecurity();
app.UseMiddleware<SecurityHeadersMiddleware>();

// The protocol paths get their own handler: the Development exception page would echo the Authorization header back.
app.UseWhen(ProtocolExceptionResponse.AppliesTo, protocol => protocol.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = ProtocolExceptionResponse.WriteAsync }));
app.UseExceptionHandler();

// Before authentication: the provider callbacks are answered inside the authentication middleware, so only a global limiter reaches them.
app.UseRateLimiter();
app.UseMiddleware<DiscoveryKillSwitchMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseSpaStaticFiles();

app.UseMiddleware<BearerRejectionMiddleware>();
app.UseAuthentication();
app.UseMiddleware<McpRequestGuardMiddleware>();
app.UseMiddleware<CsrfProtectionMiddleware>();
app.UseMiddleware<TenantScopeMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapOAuthEndpoints();
app.MapFamilyMcpServer();
app.MapDefaultEndpoints();
app.MapSpaFallback();

app.Run();

return 0;

// Exposed so WebApplicationFactory<Program> can start the app from the integration tests.
public partial class Program;
