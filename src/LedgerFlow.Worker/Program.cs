using LedgerFlow.Persistence;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
services.AddSerilog(c => c.MinimumLevel.Warning().WriteTo.Console());
services.AddDbContext<Store>(o => o.UseSqlServer(builder.Configuration["Sql"] ?? Store.Local));
services.AddSingleton(TimeProvider.System);

services.AddScoped(s => new Dispatcher(s.GetRequiredService<Store>(), TimeProvider.System, null!));
services.AddSingleton<Pump>();
services.AddHostedService(s => s.GetRequiredService<Pump>());
services.AddHostedService<Maintenance>();
services.AddHostedService<Checks>();
var app = builder.Build();
if (args.Contains("migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<Store>().Database.MigrateAsync();
    return;
}
app.MapGet("/health/live", () => Results.Ok());
app.MapGet("/health/ready", async (Store db, Pump pump) => pump.Connected && await db.Ready() ? Results.Ok() : Results.StatusCode(503));
app.Run();
