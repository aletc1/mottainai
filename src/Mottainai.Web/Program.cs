using Mottainai.Web.Application;
using Mottainai.Web.Hosting;
using Mottainai.Web.Infrastructure;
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
builder.AddEnableBankingSpike();
builder.Services.AddApplication();

builder.Services.AddTransportSecurity();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseTransportSecurity();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseSpaStaticFiles();

app.MapControllers();
app.MapDefaultEndpoints();
app.MapSpaFallback();

app.Run();

return 0;

// Exposed so WebApplicationFactory<Program> can start the app from the integration tests.
public partial class Program;
