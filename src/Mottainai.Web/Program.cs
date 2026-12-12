using System.Text.Json.Serialization;
using Mottainai.Web.Application;
using Mottainai.Web.Hosting;
using Mottainai.Web.Infrastructure;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.Persistence;
using Mottainai.Web.Spike.EnableBanking;

// "migrate" applies the database migrations and seeds and exits; it does not start the web host.
if (args is [MigrationRunner.Verb, ..])
{
    return await MigrationRunner.RunAsync(args[1..]);
}

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddInfrastructure();
builder.AddAuthenticationAndSessions();
builder.AddEnableBankingSpike();
builder.Services.AddApplication();

builder.Services.AddTransportSecurity();
builder.Services.AddSignInRateLimiting();
builder.Services.AddControllers(options =>
    {
        // Third layer of CSRF protection: every unsafe action needs the antiforgery token (header X-XSRF-TOKEN), after the Origin and custom-header checks.
        options.Filters.Add<AntiforgeryFilter>();
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseTransportSecurity();
app.UseExceptionHandler();

// Before authentication: the provider callbacks are answered inside the authentication middleware, so only a global limiter reaches them.
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseSpaStaticFiles();

app.UseAuthentication();
app.UseMiddleware<CsrfProtectionMiddleware>();
app.UseMiddleware<TenantScopeMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapDefaultEndpoints();
app.MapSpaFallback();

app.Run();

return 0;

// Exposed so WebApplicationFactory<Program> can start the app from the integration tests.
public partial class Program;
