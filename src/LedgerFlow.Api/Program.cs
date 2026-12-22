using LedgerFlow.Persistence;
using Microsoft.EntityFrameworkCore;
using Serilog;
using OpenTelemetry.Trace;
var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
services.AddSerilog(c => c.MinimumLevel.Warning().WriteTo.Console());
services.AddDbContext<Store>(o => o.UseSqlServer(builder.Configuration["Sql"] ?? Store.Local));
services.AddSingleton(TimeProvider.System);
services.AddOpenTelemetry().WithTracing(t => t.AddAspNetCoreInstrumentation());
if (!args.Contains("migrate")) LedgerFlow.Api.Startup.Configure(builder);
var app = builder.Build();
if (args.Contains("migrate"))
{
    using var scope = app.Services.CreateScope();
    var store = scope.ServiceProvider.GetRequiredService<Store>();
    await store.Database.MigrateAsync();
    if (builder.Configuration["AppPassword"] is string password)
        await Provision.Runtime(store, password);
    return;
}
if (args.FirstOrDefault() is "demo" or "enroll" or "replay" or "reset-mfa") { await LedgerFlow.Api.Commands.Run(app, args); return; }
app.MapGet("/health/cache", async (LedgerFlow.Infrastructure.CurrencyCache cache) =>
    await cache.Healthy() ? Results.Ok() : Results.StatusCode(503));
app.MapGet("/health/live", () => Results.Ok());
app.MapGet("/health/ready", async (Store db) => await db.Ready() ? Results.Ok() : Results.StatusCode(503));
LedgerFlow.Api.Startup.Routes(app);
if (app.Environment.IsEnvironment("Test") && builder.Configuration["StaticRoot"] is string path)
{
    var files = new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(path) };
    app.UseStaticFiles(files);
    app.MapFallbackToFile("index.html", files);
}
app.Run();



